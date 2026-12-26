using Microsoft.AspNetCore.Http;
using Ralphy.Api.Portfolio.DTOs.ShoppingList;

namespace Ralphy.Api.Portfolio.Services.Interfaces
{
    public interface IShoppingListService
    {
        Task<ParseShoppingListResponseDto> ParseShoppingListAsync(IFormFile image);
    }
}