using Ralphy.Api.Entities;

namespace Ralphy.Api.Portfolio.Repositories
{
    public interface IPostTagRepository
    {
        Task AddAsync(PostTag postTag);

        Task RemoveAsync(PostTag postTag);

        Task<IEnumerable<PostTag>> GetByPostIdAsync(int postId);

        Task RemoveAllByPostIdAsync(int postId);
    }
}