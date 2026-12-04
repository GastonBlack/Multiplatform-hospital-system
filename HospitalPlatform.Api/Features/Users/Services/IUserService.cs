using HospitalPlatform.Api.Features.Users.DTOs;

namespace HospitalPlatform.Api.Features.Users.Services;

public interface IUserService
{
    Task<GetUserProfile> GetProfileAsync(Guid userId);
    // Stages account changes for the caller to save with any profile changes.
    Task UpdateEmployeeDetailsAsync(Guid userId, UpdateEmployeeRequest request, CancellationToken cancellationToken);
    Task<string> RegisterEmployeeNumberAsync(Guid userId);
}
