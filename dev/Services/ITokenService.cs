using NetRestApiSubscriptions.Models;

namespace NetRestApiSubscriptions.Services
{
    public interface ITokenService
    {
        Task<(string accessToken, RefreshToken refreshToken)> CreateTokensAsync(ApplicationUser user);
        Task<string?> CreateAccessTokenForUserAsync(ApplicationUser user);
    }
}

