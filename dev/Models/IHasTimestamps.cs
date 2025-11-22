namespace NetRestApiSubscriptions.Models
{
    public interface IHasTimestamps
    {
        DateTime CreatedAtUtc { get; set; }
        DateTime UpdatedAtUtc { get; set; }
    }
}
