using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.IdentityModel.Tokens;
using Microsoft.Extensions.Options;
using NetRestApiSubscriptions.Models;
using NetRestApiSubscriptions.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.IdentityModel.Tokens.Jwt;

namespace NetRestApiSubscriptions.Services
{
    public class TokenSettings
    {
        public string Key { get; set; } = null!;
        public string Issuer { get; set; } = null!;
        public string Audience { get; set; } = null!;
        public int AccessTokenExpirationMinutes { get; set; }
        public int RefreshTokenExpirationDays { get; set; }
    }

    public class TokenService : ITokenService
    {
        private readonly TokenSettings _settings;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ApplicationDbContext _db;
        private readonly IRedisTokenStore _redis;

        public TokenService(IOptions<TokenSettings> settings, UserManager<ApplicationUser> userManager, ApplicationDbContext db, IRedisTokenStore redis)
        {
            _settings = settings.Value;
            _userManager = userManager;
            _db = db;
            _redis = redis;
        }

        public async Task<(string accessToken, RefreshToken refreshToken)> CreateTokensAsync(ApplicationUser user)
        {
            var jti = Guid.NewGuid().ToString();
            var authClaims = new List<Claim>
            {
                new Claim(JwtRegisteredClaimNames.Sub, user.Id),
                new Claim(JwtRegisteredClaimNames.Email, user.Email ?? string.Empty),
                new Claim(JwtRegisteredClaimNames.Jti, jti),
                new Claim(ClaimTypes.Name, user.UserName ?? string.Empty)
            };

            var roles = await _userManager.GetRolesAsync(user);
            foreach(var r in roles) {
                authClaims.Add(new Claim(ClaimTypes.Role, r));
            }

            var authSigningKey = new SymmetricSecurityKey(
                System.Text.Encoding.UTF8.GetBytes(_settings.Key)
            );

            var token = new JwtSecurityToken(
                issuer: _settings.Issuer,
                audience: _settings.Audience,
                expires: DateTime.UtcNow.AddMinutes(_settings.AccessTokenExpirationMinutes),
                claims: authClaims,
                signingCredentials: new SigningCredentials(authSigningKey, SecurityAlgorithms.HmacSha256)
            );

            var jwt = new JwtSecurityTokenHandler().WriteToken(token);

            await _redis.StoreAccessTokenAsync(jti, user.Id, token.ValidTo);

            var refreshToken = new RefreshToken
            {
                JwtId = token.Id ?? Guid.NewGuid().ToString(),
                Token = GenerateRandomToken(),
                CreationDate = DateTime.UtcNow,
                ExpiryDate = DateTime.UtcNow.AddDays(_settings.RefreshTokenExpirationDays),
                UserId = user.Id
            };
            await _redis.StoreRefreshTokenAsync(refreshToken);
            return (jwt, refreshToken);
        }

        public async Task<string?> CreateAccessTokenForUserAsync(ApplicationUser user){
            var (access, _) = await CreateTokensAsync(user);
            return access;
        }

        private string GenerateRandomToken()
        {
            var randomNumber = new byte[64];
            using var rng = RandomNumberGenerator.Create();
            rng.GetBytes(randomNumber);
            return Convert.ToBase64String(randomNumber);
        }
    }
}