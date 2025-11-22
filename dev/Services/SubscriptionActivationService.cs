using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NetRestApiSubscriptions.Data;

namespace NetRestApiSubscriptions.Services
{
    public class SubscriptionActivationService : BackgroundService
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly ILogger<SubscriptionActivationService> _logger;

        public SubscriptionActivationService(IServiceProvider serviceProvider, ILogger<SubscriptionActivationService> logger)
        {
            _serviceProvider = serviceProvider;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("Subscription activation service started at {time}", DateTime.UtcNow);

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await ActivateScheduledSubscriptionsAsync();
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error occurred while activating scheduled subscriptions");
                }

                await Task.Delay(TimeSpan.FromHours(1), stoppingToken);
            }
        }

        private async Task ActivateScheduledSubscriptionsAsync()
        {
            using var scope = _serviceProvider.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

            var now = DateTime.UtcNow;
            _logger.LogInformation("Checking scheduled subscriptions at {time}", now);

            var scheduled = await db.UserSubscriptions
                .Where(s => !s.IsActive && s.StartDate <= now)
                .ToListAsync();

            if (!scheduled.Any())
            {
                _logger.LogInformation("No subscriptions to activate.");
                return;
            }

            foreach (var sub in scheduled)
            {
                try
                {
                    var oldSubs = db.UserSubscriptions
                        .Where(u => u.UserId == sub.UserId && u.IsActive && u.Id != sub.Id);

                    foreach (var old in oldSubs){
                        old.IsActive = false;
                    }

                    sub.IsActive = true;
                    _logger.LogInformation("Activated subscription {subId} for user {userId}", sub.Id, sub.UserId);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to activate subscription {subId}", sub.Id);
                }
            }

            await db.SaveChangesAsync();
            _logger.LogInformation("Activation process complete at {time}", DateTime.UtcNow);
        }
    }
}
