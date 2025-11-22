namespace NetRestApiSubscriptions.Models
{
    public class RefreshToken
    {
        public string JwtId { get; set; } = string.Empty;
        public string Token { get; set; } = string.Empty;
        public DateTime CreationDate { get; set; }
        public DateTime ExpiryDate { get; set; }
        public string UserId { get; set; } = string.Empty;
    }
}
