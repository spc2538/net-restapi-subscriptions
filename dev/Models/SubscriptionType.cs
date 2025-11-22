namespace NetRestApiSubscriptions.Models
{
    public class SubscriptionType
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
        public decimal MonthlyPrice { get; set; }
        public int StorageLimitGB { get; set; }
        public bool HasPremiumFeatures { get; set; }

        public ICollection<UserSubscription>? UserSubscriptions { get; set; }
    }
}
