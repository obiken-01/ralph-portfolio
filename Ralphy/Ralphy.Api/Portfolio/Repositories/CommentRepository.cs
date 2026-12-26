using Microsoft.EntityFrameworkCore;
using Ralphy.Api.Data;
using Ralphy.Api.Entities;

namespace Ralphy.Api.Portfolio.Repositories
{
    public class CommentRepository : BaseRepository<Comment>, ICommentRepository
    {
        public CommentRepository(AppDbContext context) : base(context)
        {
        }

        public async Task<IEnumerable<Comment>> GetByPostIdAsync(int postId) =>
            await _dbSet
                .Where(c => c.PostId == postId)
                .OrderByDescending(c => c.CreatedAt)
                .ToListAsync();
    }
}