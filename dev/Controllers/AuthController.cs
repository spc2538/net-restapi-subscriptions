using Microsoft.AspNetCore.Mvc;
using NetRestApiSubscriptions.Models;
using NetRestApiSubscriptions.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using NetRestApiSubscriptions.Data;
using Microsoft.EntityFrameworkCore;
using System.IdentityModel.Tokens.Jwt;

namespace NetRestApiSubscriptions.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AuthController : ControllerBase
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ITokenService _tokenService;
        private readonly ApplicationDbContext _db;
        private readonly IRedisTokenStore _redis;
        private readonly IEmailService _emailService;

        public AuthController(UserManager<ApplicationUser> userManager, ITokenService tokenService, ApplicationDbContext db, IRedisTokenStore redis, IEmailService emailService)
        {
            _userManager = userManager;
            _tokenService = tokenService;
            _db = db;
            _redis = redis;
            _emailService = emailService;
        }

        [HttpPost("register")]
        public async Task<IActionResult> Register(RegisterDto model)
        {
            var user = new ApplicationUser
            {
                UserName = model.Email,
                Email = model.Email,
                FullName = model.FullName
            };

            var result = await _userManager.CreateAsync(user, model.Password);
            if (!result.Succeeded)
            {
                return BadRequest(result.Errors.Select(e => e.Description));
            }

            await _userManager.AddToRoleAsync(user, "Commoner");

            return Ok(new
            { 
                message = "User created successfully" 
            });
        }

        [HttpPost("login")]
        public async Task<IActionResult> Login(LoginDto model)
        {
            // var user = await _userManager.FindByNameAsync(model.UserName);
            var user = await _userManager.FindByEmailAsync(model.Email);
            if (user == null) return Unauthorized("Invalid credentials");
            if(!await _userManager.CheckPasswordAsync(user, model.Password))
            {
                return Unauthorized("Invalid credentials");
            }

            if (user.IsBanned)
            {
                return Unauthorized("Your account has been banned.");
            }

            var (accessToken, refreshToken) = await _tokenService.CreateTokensAsync(user);
            return Ok(new
            {
                accessToken,
                refreshToken = refreshToken.Token
            });
        }

        [HttpPost("forgot-password")]
        public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordDto model)
        {
            var user = await _userManager.FindByEmailAsync(model.Email);
            if (user == null)
                return Ok(new { message = "If the email exists, a password reset link has been sent." });

            var resetToken = await _userManager.GeneratePasswordResetTokenAsync(user);

            var encodedToken = System.Web.HttpUtility.UrlEncode(resetToken);

            var resetLink = $"{Request.Scheme}://{Request.Host}/reset-password?email={user.Email}&token={encodedToken}";

            var body = $"<p>Hi {user.FullName},</p>" +
                    $"<p>You requested a password reset. Click the link below to reset your password:</p>" +
                    $"<p><a href='{resetLink}'>Reset Password</a></p>" +
                    $"<p>If you didn't request this, ignore this email.</p>";

            await _emailService.SendEmailAsync(user.Email, "Password Reset Request", body);

            return Ok(new { message = "If the email exists, a password reset link has been sent." });
        }

        [HttpPost("reset-password")]
        public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordDto model)
        {
            var user = await _userManager.FindByEmailAsync(model.Email);
            if (user == null)
                return BadRequest("Invalid request.");

            var decodedToken = System.Web.HttpUtility.UrlDecode(model.Token);

            var result = await _userManager.ResetPasswordAsync(user, decodedToken, model.NewPassword);

            if (!result.Succeeded)
                return BadRequest(result.Errors.Select(e => e.Description));

            return Ok(new { message = "Password has been reset successfully." });
        }

        [Authorize]
        [HttpPost("logout")]
        public async Task<IActionResult> Logout(LogoutDto model)
        {
            var jwt = HttpContext.Request.Headers["Authorization"].ToString().Replace("Bearer ", "");
            var handler = new JwtSecurityTokenHandler();
            var token = handler.ReadJwtToken(jwt);
            var jti = token.Id ?? token.Claims.FirstOrDefault(c => c.Type == JwtRegisteredClaimNames.Jti)?.Value;
            if (jti != null)
            {
                await _redis.RemoveAccessTokenAsync(jti);
            }
            await _redis.InvalidateRefreshTokenAsync(model.RefreshToken);
            return Ok(new { message = "Logged out successfully." });
        }


        [Authorize]
        [HttpGet("me")]
        public async Task<IActionResult> Me()
        {
            var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
                            ?? User.FindFirst(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sub)?.Value;
            if(userId == null)
            {
                return Unauthorized();
            }

            var user = await _userManager.FindByIdAsync(userId);
            if(user == null)
            {
                return Unauthorized();
            }

            return Ok(new
            {
                user.Id,
                user.UserName,
                user.Email,
                user.FullName
            });
        }

        [Authorize]
        [HttpPut("me")]
        public async Task<IActionResult> UpdateMe(UpdateUserDto model)
        {
            var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
                            ?? User.FindFirst(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sub)?.Value;

            if (userId == null)
                return Unauthorized();

            var user = await _userManager.FindByIdAsync(userId);
            if (user == null)
                return Unauthorized();

            if (!string.IsNullOrEmpty(model.FullName))
                user.FullName = model.FullName;

            IdentityResult updateResult = IdentityResult.Success;

            if (!string.IsNullOrEmpty(model.Password))
            {
                var resetToken = await _userManager.GeneratePasswordResetTokenAsync(user);
                updateResult = await _userManager.ResetPasswordAsync(user, resetToken, model.Password);
                if (!updateResult.Succeeded)
                    return BadRequest(updateResult.Errors.Select(e => e.Description));
            }

            if (updateResult.Succeeded)
            {
                var profileResult = await _userManager.UpdateAsync(user);
                if (!profileResult.Succeeded)
                    return BadRequest(profileResult.Errors.Select(e => e.Description));
            }

            return Ok(new
            {
                message = "Profile updated successfully",
                user = new
                {
                    user.Id,
                    user.Email,
                    user.FullName
                }
            });
        }


        [HttpPost("refresh")]
        public async Task<IActionResult> Refresh(TokenRefreshRequest model)
        {
            var stored = await _redis.GetRefreshTokenAsync(model.RefreshToken);
            if (stored == null) return BadRequest("Invalid refresh token");

            if (stored.ExpiryDate < DateTime.UtcNow)
            {
                await _redis.InvalidateRefreshTokenAsync(model.RefreshToken);
                return BadRequest("Expired refresh token");
            }

            // (Optional) Immediately remove old refresh token so it can’t be reused
            await _redis.InvalidateRefreshTokenAsync(model.RefreshToken);

            await _redis.StoreRefreshTokenAsync(stored);

            var user = await _userManager.FindByIdAsync(stored.UserId);
            if (user == null) return BadRequest("User not found");

            var newTokens = await _tokenService.CreateTokensAsync(user);
            return Ok(new
            {
                accessToken = newTokens.accessToken,
                refreshToken = newTokens.refreshToken.Token
            });
        }
    }
    // DTOs
    public record RegisterDto(string Email, string Password, string? FullName);
    public record LoginDto(string Email, string Password);
    public record LogoutDto(string RefreshToken);
    public record TokenRefreshRequest(string RefreshToken);
    public record UpdateUserDto(string? Password, string? FullName);
    public record ForgotPasswordDto(string Email);
    public record ResetPasswordDto(string Email, string Token, string NewPassword);
}