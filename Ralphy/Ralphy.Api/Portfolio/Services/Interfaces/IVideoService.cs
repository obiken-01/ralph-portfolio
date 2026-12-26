using Microsoft.AspNetCore.Http;
using Ralphy.Api.Portfolio.DTOs.Photos;

namespace Ralphy.Api.Portfolio.Services.Interfaces
{
    public interface IVideoService
    {
        Task<PhotoDto> UploadVideoAsync(
            IFormFile file,
            int postId,
            string? caption,
            int userId);

        Task<IEnumerable<PhotoDto>> GetVideosByPostIdAsync(int postId);

        Task DeleteAsync(int id, int userId);
    }
}