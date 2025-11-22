using StackExchange.Redis;
using System.Text.Json;
using NetRestApiSubscriptions.Models;

namespace NetRestApiSubscriptions.Services
{
    public class RedisTokenStore : IRedisTokenStore
    {
        private readonly IDatabase _db;
        private readonly IConnectionMultiplexer _redis;
        private readonly string _prefix = "refresh_token:";

        public RedisTokenStore(IConnectionMultiplexer redis)
        {
            _redis = redis;
            _db = redis.GetDatabase();
        }

        public async Task StoreRefreshTokenAsync(RefreshToken token)
        {
            var key = _prefix + token.Token;
            var json = JsonSerializer.Serialize(token);
            var expiry = token.ExpiryDate - DateTime.UtcNow;
            await _db.StringSetAsync(key, json, expiry);
        }

        public async Task<RefreshToken?> GetRefreshTokenAsync(string token)
        {
            var key = _prefix + token;
            var json = await _db.StringGetAsync(key);
            if (json.IsNullOrEmpty) return null;
            return JsonSerializer.Deserialize<RefreshToken>(json!);
        }

        public async Task InvalidateRefreshTokenAsync(string token)
        {
            var key = _prefix + token;
            await _db.KeyDeleteAsync(key);
        }

        public async Task StoreAccessTokenAsync(string jwtId, string userId, DateTime expiry)
        {
            var key = $"access_token:{jwtId}";
            var ttl = expiry - DateTime.UtcNow;
            if (ttl < TimeSpan.Zero) ttl = TimeSpan.FromMinutes(5);
            await _db.StringSetAsync(key, userId, ttl);
        }

        public async Task<bool> IsAccessTokenValidAsync(string jwtId)
        {
            var key = $"access_token:{jwtId}";
            return await _db.KeyExistsAsync(key);
        }

        public async Task RemoveAccessTokenAsync(string jwtId)
        {
            var key = $"access_token:{jwtId}";
            await _db.KeyDeleteAsync(key);
        }

        public async Task RemoveAllTokensForUserAsync(string userId)
        {
            var server = _redis.GetServer(_redis.GetEndPoints().First());

            var accessKeys = server.Keys(pattern: "access_token:*");
            foreach (var key in accessKeys)
            {
                var storedUserId = await _db.StringGetAsync(key);
                if (storedUserId == userId)
                    await _db.KeyDeleteAsync(key);
            }

            var refreshKeys = server.Keys(pattern: "refresh_token:*");
            foreach (var key in refreshKeys)
            {
                var json = await _db.StringGetAsync(key);
                if (!json.IsNullOrEmpty)
                {
                    var refresh = JsonSerializer.Deserialize<RefreshToken>(json!);
                    if (refresh?.UserId == userId)
                        await _db.KeyDeleteAsync(key);
                }
            }
        }
    }
}
