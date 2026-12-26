using Ralphy.Api.Data;
using Ralphy.Api.Entities.Enums;
using Microsoft.EntityFrameworkCore;
using Ralphy.Api.Entities;

namespace Ralphy.Api.Portfolio.Repositories
{
    public class RefreshTokenRepository : BaseRepository<RefreshToken>, IRefreshTokenRepository
    {
        public RefreshTokenRepository(AppDbContext context) : base(context)
        {
        }

        public async Task<RefreshToken?> GetByTokenAsync(string token) =>
            await _dbSet
                .FirstOrDefaultAsync(rt => rt.Token == token);

        public async Task<IEnumerable<RefreshToken>> GetActiveTokensByUserIdAsync(int userId) =>
            await _dbSet
                // Ids repeat across account types; without this, signing in to the blog
                // ends the sessions of whoever has the same number elsewhere.
                .Where(rt => rt.UserId == userId
                    && rt.UserType == UserType.Ralphy
                    && rt.RevokedAt == null
                    && rt.ExpiresAt > DateTime.UtcNow)
                .ToListAsync();

        public async Task RevokeAllUserTokensAsync(int userId)
        {
            var activeTokens = await GetActiveTokensByUserIdAsync(userId);
            foreach (var token in activeTokens)
            {
                token.RevokedAt = DateTime.UtcNow;
                _dbSet.Update(token);
            }
        }
    }
}