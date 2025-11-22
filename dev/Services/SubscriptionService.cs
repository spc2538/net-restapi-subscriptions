using NetRestApiSubscriptions.Data;
using NetRestApiSubscriptions.Models;
using Microsoft.EntityFrameworkCore;

namespace NetRestApiSubscriptions.Services
{
    public class SubscriptionService : ISubscriptionService
    {
        private readonly ApplicationDbContext _db;

        public SubscriptionService(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<UserSubscription> PurchaseOrUpgradeAsync(string userId, int newSubscriptionTypeId)
        {
            var user = await _db.Users
                .Include(u => u.UserSubscriptions!)
                .ThenInclude(us => us.SubscriptionType)
                .FirstOrDefaultAsync(u => u.Id == userId);

            if (user == null)
            {
                throw new Exception("User not found");
            }

            var newType = await _db.SubscriptionTypes.FindAsync(newSubscriptionTypeId)
                ?? throw new Exception("Subscription type not found");

            var activeSub = user.UserSubscriptions?.FirstOrDefault(s => s.IsActive);

            if (activeSub == null)
            {
                var freshSub = new UserSubscription
                {
                    UserId = userId,
                    SubscriptionTypeId = newType.Id,
                    StartDate = DateTime.UtcNow,
                    EndDate = DateTime.UtcNow.AddMonths(1),
                    IsActive = true,
                    CreditApplied = 0,
                    AmountPaid = newType.MonthlyPrice
                };

                _db.UserSubscriptions.Add(freshSub);
                await _db.SaveChangesAsync();
                return freshSub;
            }

            var oldPrice = activeSub.SubscriptionType.MonthlyPrice;
            var newPrice = newType.MonthlyPrice;

            if (newPrice > oldPrice)
            {
                var remainingDays = (activeSub.EndDate - DateTime.UtcNow).TotalDays;
                var totalDays = (activeSub.EndDate - activeSub.StartDate).TotalDays;
                decimal credit = 0;

                if (remainingDays > 0)
                    credit = oldPrice * (decimal)(remainingDays / totalDays);

                activeSub.IsActive = false;

                decimal finalAmount = newPrice - credit;
                if (finalAmount < 0) finalAmount = 0;

                var newSub = new UserSubscription
                {
                    UserId = userId,
                    SubscriptionTypeId = newType.Id,
                    StartDate = DateTime.UtcNow,
                    EndDate = DateTime.UtcNow.AddMonths(1),
                    IsActive = true,
                    CreditApplied = credit,
                    AmountPaid = finalAmount
                };

                _db.UserSubscriptions.Add(newSub);
                await _db.SaveChangesAsync();
                return newSub;
            }
            else if (newPrice < oldPrice)
            {
                var scheduled = new UserSubscription
                {
                    UserId = userId,
                    SubscriptionTypeId = newType.Id,
                    StartDate = activeSub.EndDate,
                    EndDate = activeSub.EndDate.AddMonths(1),
                    IsActive = false,
                    CreditApplied = 0,
                    AmountPaid = newPrice
                };

                _db.UserSubscriptions.Add(scheduled);
                await _db.SaveChangesAsync();

                return scheduled;
            }
            else
            {
                activeSub.EndDate = activeSub.EndDate.AddMonths(1);
                await _db.SaveChangesAsync();
                return activeSub;
            }
        }


        public async Task<UserSubscription?> GetActiveSubscriptionAsync(string userId)
        {
            return await _db.UserSubscriptions
                .Include(s => s.SubscriptionType)
                .FirstOrDefaultAsync(s => s.UserId == userId && s.IsActive);
        }
    }
}
