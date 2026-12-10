using HospitalPlatform.Api.Features.Users.DTOs;

namespace HospitalPlatform.Api.Features.Users.Services;

public interface IUserService
{
    Task SuspendAsync(Guid actorId, Guid userId, CancellationToken cancellationToken);
    Task DeactivateAsync(Guid actorId, Guid userId, CancellationToken cancellationToken);
    Task ReactivateAsync(Guid actorId, Guid userId, CancellationToken cancellationToken);
    Task ActivateVerifiedPatientAsync(Guid receptionistId, Guid userId, DateTimeOffset verifiedAt, CancellationToken cancellationToken);
    Task<GetUserProfile> GetProfileAsync(Guid userId);
    // Stages account changes for the caller to save with any profile changes.
    Task UpdateEmployeeDetailsAsync(Guid userId, UpdateEmployeeRequest request, CancellationToken cancellationToken);
    Task<string> RegisterEmployeeNumberAsync(Guid userId);
}
