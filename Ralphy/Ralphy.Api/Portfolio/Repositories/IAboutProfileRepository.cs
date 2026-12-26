using Ralphy.Api.Entities;

namespace Ralphy.Api.Portfolio.Repositories
{
    public interface IAboutProfileRepository
    {
        Task<AboutProfile?> GetAsync();

        Task<AboutProfile> CreateAsync(AboutProfile profile);

        Task UpdateAsync(AboutProfile profile);
    }
}