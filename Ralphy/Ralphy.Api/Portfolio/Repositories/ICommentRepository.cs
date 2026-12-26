using Ralphy.Api.Entities;

namespace Ralphy.Api.Portfolio.Repositories
{
    public interface ICommentRepository : IBaseRepository<Comment>
    {
        Task<IEnumerable<Comment>> GetByPostIdAsync(int postId);
    }
}