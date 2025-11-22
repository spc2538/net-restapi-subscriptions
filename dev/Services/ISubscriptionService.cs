using NetRestApiSubscriptions.Models;
using System.Threading.Tasks;

namespace NetRestApiSubscriptions.Services
{
    public interface ISubscriptionService
    {
        Task<UserSubscription> PurchaseOrUpgradeAsync(string userId, int newSubscriptionTypeId);
        Task<UserSubscription?> GetActiveSubscriptionAsync(string userId);
    }
}
