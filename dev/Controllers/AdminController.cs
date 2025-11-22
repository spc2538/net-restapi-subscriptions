using System.Security.Claims;
using System;
using System.Collections.Generic;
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
    public class AdminController : ControllerBase
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ITokenService _tokenService;
        private readonly IRedisTokenStore _redis;
        private readonly ApplicationDbContext _db;

        public AdminController(UserManager<ApplicationUser> userManager, ITokenService tokenService, IRedisTokenStore redis, ApplicationDbContext db)
        {
            _userManager = userManager;
            _tokenService = tokenService;
            _redis = redis;
            _db = db;
        }

        [Authorize(Roles = "Administrator")]
        [HttpGet("users")]
        public async Task<IActionResult> ListUsers()
        {
            var users = await _userManager.Users
                .Select(u => new {
                    u.Id,
                    u.UserName,
                    u.Email,
                    u.FullName
                })
                .ToListAsync();

            return Ok(users);
        }

        [HttpPost("loginas")]
        public async Task<IActionResult> LoginAs([FromQuery] string email)
        {
            var user = await _userManager.FindByEmailAsync(email);
            if (user == null)
            {
                return NotFound(new { message = "User not found" });
            }

            var (access, refresh) = await _tokenService.CreateTokensAsync(user);

            return Ok(new
            {
                impersonatedUser = user.Email,
                accessToken = access,
                refreshToken = refresh.Token
            });
        }

        [Authorize(Roles = "Administrator")]
        [HttpPost("ban")]
        public async Task<IActionResult> BanUser([FromQuery] string email)
        {
            var user = await _userManager.FindByEmailAsync(email);
            if (user == null)
            {
                return NotFound(new { message = "User not found" });
            }

            user.IsBanned = true;
            await _userManager.UpdateAsync(user);
            await _redis.RemoveAllTokensForUserAsync(user.Id);
            return Ok(new { message = $"User {email} has been banned." });
        }

        [Authorize(Roles = "Administrator")]
        [HttpPost("unban")]
        public async Task<IActionResult> UnbanUser([FromQuery] string email)
        {
            var user = await _userManager.FindByEmailAsync(email);
            if (user == null)
            {
                return NotFound(new { message = "User not found" });
            }

            user.IsBanned = false;
            await _userManager.UpdateAsync(user);
            return Ok(new { message = $"User {email} has been unbanned." });
        }

        [Authorize(Roles = "Administrator")]
        [HttpPost("assign-subscription")]
        public async Task<IActionResult> AssignSubscription([FromBody] AssignSubscriptionRequest request)
        {
            var user = await _userManager.FindByEmailAsync(request.Email);
            if (user == null)
            {
                return NotFound(new { message = "User not found" });
            }

            var subscriptionType = await _db.SubscriptionTypes.FindAsync(request.SubscriptionTypeId);
            if (subscriptionType == null)
                return NotFound(new { message = "Subscription type not found" });

            var activeSubscriptions = await _db.UserSubscriptions
                .Where(s => s.UserId == user.Id && s.IsActive)
                .ToListAsync();

            foreach (var sub in activeSubscriptions)
            {
                sub.IsActive = false;
                sub.UpdatedAtUtc = DateTime.UtcNow;
            }

            var startDate = DateTime.UtcNow;
            var endDate = startDate.AddDays(request.DurationDays);

            var newSub = new UserSubscription
            {
                UserId = user.Id,
                SubscriptionTypeId = subscriptionType.Id,
                StartDate = startDate,
                EndDate = endDate,
                IsActive = true,
                AmountPaid = 0,
                CreditApplied = 0
            };

            _db.UserSubscriptions.Add(newSub);

            await _db.SaveChangesAsync();

            return Ok(new
            {
                message = $"Subscription '{subscriptionType.Name}' assigned to {user.Email} for {request.DurationDays} days.",
                subscription = new
                {
                    subscriptionType.Name,
                    newSub.StartDate,
                    newSub.EndDate,
                    newSub.IsActive
                }
            });
        }

        [Authorize(Roles = "Administrator")]
        [HttpPost("create-subscription-type")]
        public async Task<IActionResult> CreateSubscriptionType([FromBody] SubscriptionTypeCreateRequest request)
        {
            var newType = new SubscriptionType
            {
                Name = request.Name,
                MonthlyPrice = request.MonthlyPrice,
                StorageLimitGB = request.StorageLimitGB,
                HasPremiumFeatures = request.HasPremiumFeatures
            };

            _db.SubscriptionTypes.Add(newType);
            await _db.SaveChangesAsync();

            return Ok(new
            {
                message = $"Subscription type '{newType.Name}' created successfully.",
                subscriptionType = newType
            });
        }

        [Authorize(Roles = "Administrator")]
        [HttpPut("update-subscription-type/{id}")]
        public async Task<IActionResult> UpdateSubscriptionType(int id, [FromBody] SubscriptionTypeUpdateRequest request)
        {
            var subType = await _db.SubscriptionTypes.FindAsync(id);
            if (subType == null)
                return NotFound(new { message = "Subscription type not found." });

            if (request.Name != null)
            {
                subType.Name = request.Name;
            }

            if (request.MonthlyPrice.HasValue)
            {
                subType.MonthlyPrice = request.MonthlyPrice.Value;
            }

            if (request.StorageLimitGB.HasValue)
            {
                subType.StorageLimitGB = request.StorageLimitGB.Value;
            }

            if (request.HasPremiumFeatures.HasValue)
            {
                subType.HasPremiumFeatures = request.HasPremiumFeatures.Value;
            }

            await _db.SaveChangesAsync();

            return Ok(new
            {
                message = $"Subscription type '{subType.Name}' updated successfully.",
                updated = subType
            });
        }

        [Authorize(Roles = "Administrator")]
        [HttpDelete("delete-subscription-type/{id}")]
        public async Task<IActionResult> DeleteSubscriptionType(int id)
        {
            var subType = await _db.SubscriptionTypes.FindAsync(id);
            if (subType == null)
            {
                return NotFound(new { message = "Subscription type not found." });
            }

            bool isInUse = await _db.UserSubscriptions.AnyAsync(s => s.SubscriptionTypeId == id);
            if (isInUse)
            {
                return BadRequest(new { message = "Cannot delete subscription type — it is assigned to one or more users." });
            }

            _db.SubscriptionTypes.Remove(subType);
            await _db.SaveChangesAsync();

            return Ok(new { message = $"Subscription type '{subType.Name}' deleted successfully." });
        }


    }

    public record AssignSubscriptionRequest(string Email, int SubscriptionTypeId, int DurationDays);
    public record SubscriptionTypeCreateRequest(string Name, decimal MonthlyPrice, int StorageLimitGB, bool HasPremiumFeatures);
    public record SubscriptionTypeUpdateRequest(string? Name, decimal? MonthlyPrice, int? StorageLimitGB, bool? HasPremiumFeatures);
}