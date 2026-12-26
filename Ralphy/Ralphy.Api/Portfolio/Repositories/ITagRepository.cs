using Ralphy.Api.Entities;

namespace Ralphy.Api.Portfolio.Repositories
{
    public interface ITagRepository : IBaseRepository<Tag>
    {
        Task<Tag?> GetByNameAsync(string name);

        /// <summary>Tags with at least one published post.</summary>
        Task<IEnumerable<Tag>> GetPublishedAsync();

        Task<bool> ExistsAsync(string name);
    }
}
