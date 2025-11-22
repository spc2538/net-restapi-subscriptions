using Microsoft.AspNetCore.Mvc;
using Stripe;
using Stripe.Checkout;
using NetRestApiSubscriptions.Services;
using NetRestApiSubscriptions.Data;
using Microsoft.EntityFrameworkCore;

namespace NetRestApiSubscriptions.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class StripeWebhookController : ControllerBase
    {
        private readonly ISubscriptionService _subscriptionService;
        private readonly ApplicationDbContext _db;
        private readonly ILogger<StripeWebhookController> _logger;
        private readonly IConfiguration _config;

        public StripeWebhookController(
            ISubscriptionService subscriptionService,
            ApplicationDbContext db,
            ILogger<StripeWebhookController> logger,
            IConfiguration config)
        {
            _subscriptionService = subscriptionService;
            _db = db;
            _logger = logger;
            _config = config;
        }

        [HttpPost]
        public async Task<IActionResult> Index()
        {
            var json = await new StreamReader(HttpContext.Request.Body).ReadToEndAsync();

            try
            {
                var webhookSecret = _config["Stripe:WebhookSecret"];
                var stripeEvent = EventUtility.ConstructEvent(
                    json,
                    Request.Headers["Stripe-Signature"],
                    webhookSecret
                );

                if (stripeEvent.Type == "checkout.session.completed")
                {
                    var session = stripeEvent.Data.Object as Session;
                    _logger.LogInformation("Stripe webhook received raw body: {Body}", json);
                    _logger.LogInformation("Stripe-Signature: {Signature}", Request.Headers["Stripe-Signature"].ToString());

                    if (session != null)
                    {

                        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == session.CustomerEmail);
                        if (user == null)
                        {
                            _logger.LogWarning("Stripe ===== No user found for email {Email}", session.CustomerEmail);
                            return Ok();
                        }
                        else
                        {
                            _logger.LogInformation("Stripe ======= User found: {Email}", user.Email);
                        }

                        if (user != null)
                        {
                            if (session.Metadata.TryGetValue("PlanId", out string planIdStr) && int.TryParse(planIdStr, out int planId))
                            {
                                var subType = await _db.SubscriptionTypes.FindAsync(planId);
                                if (subType != null)
                                {
                                    await _subscriptionService.PurchaseOrUpgradeAsync(user.Id, subType.Id);
                                    _logger.LogInformation($"Subscription upgraded for user {user.Email} to {subType.Name}");
                                }
                            }
                        }
                    }
                }

                return Ok();
            }
            catch (StripeException e)
            {
                _logger.LogError(e, "Stripe webhook error");
                return BadRequest();
            }
        }
    }
}
