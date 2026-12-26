using Microsoft.AspNetCore.Http;

namespace Ralphy.Api.Services
{
    public interface IAnthropicService
    {
        Task<string> ParseShoppingListAsync(IFormFile image);
    }
}