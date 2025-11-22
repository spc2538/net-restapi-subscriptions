using NetRestApiSubscriptions.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using Stripe.Checkout;

using NetRestApiSubscriptions.Data;
using Microsoft.EntityFrameworkCore;

namespace NetRestApiSubscriptions.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class SubscriptionController : ControllerBase
    {
        private readonly ISubscriptionService _subscriptionService;
        private readonly ApplicationDbContext _db;

        public SubscriptionController(ISubscriptionService subscriptionService, ApplicationDbContext db)
        {
            _subscriptionService = subscriptionService;
            _db = db;
        }


        [HttpGet("me")]
        public async Task<IActionResult> GetMySubscription()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
            var sub = await _subscriptionService.GetActiveSubscriptionAsync(userId);

            if (sub == null)
                return Ok(new { Active = false });

            return Ok(new
            {
                Active = true,
                sub.SubscriptionType.Name,
                sub.SubscriptionType.StorageLimitGB,
                sub.SubscriptionType.HasPremiumFeatures,
                sub.StartDate,
                sub.EndDate,
                sub.AmountPaid,
                sub.CreditApplied
            });
        }

        [HttpPost("purchase")]
        public async Task<IActionResult> Purchase([FromBody] int subscriptionTypeId)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
            var newSub = await _subscriptionService.PurchaseOrUpgradeAsync(userId, subscriptionTypeId);
            return Ok(new
            {
                Message = "Subscription upgraded successfully",
                Subscription = new
                {
                    newSub.SubscriptionType.Name,
                    newSub.StartDate,
                    newSub.EndDate,
                    newSub.AmountPaid,
                    newSub.CreditApplied
                }
            });
        }

        [HttpGet("plans")]
        [AllowAnonymous]
        public async Task<IActionResult> GetSubscriptionTypes()
        {
            var types = await _db.SubscriptionTypes
                .OrderBy(t => t.MonthlyPrice)
                .Select(t => new
                {
                    t.Id,
                    t.Name,
                    t.MonthlyPrice,
                    t.StorageLimitGB,
                    t.HasPremiumFeatures
                })
                .ToListAsync();

            return Ok(types);
        }

        [HttpGet("history")]
        public async Task<IActionResult> GetSubscriptionHistory()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;

            var history = await _db.UserSubscriptions
                .Where(s => s.UserId == userId)
                .OrderByDescending(s => s.UpdatedAtUtc)
                .Select(s => new
                {
                    s.SubscriptionType.Name,
                    s.SubscriptionType.MonthlyPrice,
                    s.SubscriptionType.StorageLimitGB,
                    s.SubscriptionType.HasPremiumFeatures,
                    s.StartDate,
                    s.EndDate,
                    s.AmountPaid,
                    s.CreditApplied,
                    s.CreatedAtUtc,
                    s.UpdatedAtUtc
                })
                .ToListAsync();

            if (!history.Any())
                return Ok(new { message = "No subscriptions found for this user." });

            return Ok(history);
        }

        [HttpPost("create-checkout-session")]
        [Authorize]
        public async Task<IActionResult> CreateCheckoutSession([FromBody] int subscriptionTypeId)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
            var user = await _db.Users.FindAsync(userId);
            var subType = await _db.SubscriptionTypes.FindAsync(subscriptionTypeId);

            if (subType == null)
                return BadRequest(new { message = "Invalid subscription type." });

            var domain = $"{Request.Scheme}://{Request.Host}";
            var options = new SessionCreateOptions
            {
                PaymentMethodTypes = new List<string> { "card" },
                LineItems = new List<SessionLineItemOptions>
                {
                    new()
                    {
                        PriceData = new SessionLineItemPriceDataOptions
                        {
                            Currency = "mxn",
                            UnitAmount = (long)(subType.MonthlyPrice * 100), // Convert dollars to cents
                            ProductData = new SessionLineItemPriceDataProductDataOptions
                            {
                                Name = subType.Name
                            }
                        },
                        Quantity = 1
                    }
                },
                Mode = "payment",
                CustomerEmail = user.Email,
                Metadata = new Dictionary<string, string>
                {
                    { "PlanId", subscriptionTypeId.ToString() }
                },
                SuccessUrl = $"{domain}/home/success?session_id={{CHECKOUT_SESSION_ID}}",
                CancelUrl = $"{domain}/home/cancel"
            };

            var service = new SessionService();
            var session = await service.CreateAsync(options);

            return Ok(new { url = session.Url });
        }

        [HttpGet("verify-session")]
        [AllowAnonymous]
        public async Task<IActionResult> VerifySession([FromQuery] string session_id)
        {
            if (string.IsNullOrEmpty(session_id))
                return BadRequest(new { message = "Missing session_id." });

            var service = new SessionService();
            var session = await service.GetAsync(session_id);

            if (session == null)
                return NotFound(new { message = "Session not found." });

            var paymentStatus = session.PaymentStatus;

            if (paymentStatus == "paid")
            {
                return Ok(new
                {
                    success = true,
                    message = "Payment verified successfully.",
                    session.CustomerEmail,
                    session.AmountTotal,
                    session.Currency,
                    session.Metadata
                });
            }
            else
            {
                return Ok(new
                {
                    success = false,
                    message = $"Payment not completed. Status: {paymentStatus}",
                    session.CustomerEmail
                });
            }
        }


    }
}
