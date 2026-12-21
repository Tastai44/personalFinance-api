using PersonalFinance.API.Models.DTOs.Requests;
using PersonalFinance.API.Models.DTOs.Responses;

namespace PersonalFinance.API.Services.Interfaces;

public interface IUserService
{
    Task<UserResponse> GetCurrentAsync(CancellationToken cancellationToken);
    Task<UserResponse> UpdateProfileAsync(UpdateProfileRequest request, CancellationToken cancellationToken);
    Task ChangePasswordAsync(ChangePasswordRequest request, CancellationToken cancellationToken);
}
