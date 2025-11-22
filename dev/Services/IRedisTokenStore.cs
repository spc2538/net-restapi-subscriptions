using NetRestApiSubscriptions.Models;

namespace NetRestApiSubscriptions.Services
{
    public interface IRedisTokenStore
    {
        Task StoreRefreshTokenAsync(RefreshToken token);
        Task<RefreshToken?> GetRefreshTokenAsync(string token);
        Task InvalidateRefreshTokenAsync(string token);
        Task StoreAccessTokenAsync(string jwtId, string userId, DateTime expiry);
        Task<bool> IsAccessTokenValidAsync(string jwtId);
        Task RemoveAccessTokenAsync(string jwtId);
        Task RemoveAllTokensForUserAsync(string jwtId);
    }
}
