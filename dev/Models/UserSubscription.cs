using System.ComponentModel.DataAnnotations.Schema;

namespace NetRestApiSubscriptions.Models
{
    public class UserSubscription : IHasTimestamps
    {
        public int Id { get; set; }

        [ForeignKey("User")]
        public string UserId { get; set; } = null!;
        public ApplicationUser User { get; set; } = null!;

        [ForeignKey("SubscriptionType")]
        public int SubscriptionTypeId { get; set; }
        public SubscriptionType SubscriptionType { get; set; } = null!;

        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public bool IsActive { get; set; } = true;

        public decimal? CreditApplied { get; set; }
        public decimal? AmountPaid { get; set; }

        public DateTime CreatedAtUtc { get; set; }
        public DateTime UpdatedAtUtc { get; set; }
    }
}
