using Ralphy.Api.Portfolio.DTOs.Auth;

namespace Ralphy.Api.Portfolio.Services.Interfaces
{
    public interface IAuthService
    {
        Task<LoginResponseDto> RegisterAsync(RegisterRequestDto request);

        Task<LoginResponseDto> LoginAsync(LoginRequestDto request);

        Task<LoginResponseDto> RefreshTokenAsync(RefreshTokenRequestDto request);

        Task RevokeTokenAsync(string refreshToken);
    }
}