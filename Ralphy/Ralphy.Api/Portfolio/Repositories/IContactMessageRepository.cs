using Ralphy.Api.Entities;

namespace Ralphy.Api.Portfolio.Repositories
{
    public interface IContactMessageRepository
    {
        Task<List<ContactMessage>> GetAllAsync();

        Task<ContactMessage?> GetByIdAsync(int id);

        Task<int> GetUnreadCountAsync();

        Task<ContactMessage> CreateAsync(ContactMessage message);

        Task UpdateAsync(ContactMessage message);

        Task DeleteAsync(ContactMessage message);
    }
}