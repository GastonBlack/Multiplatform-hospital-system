using HospitalPlatform.Api.Features.Availability.DTOs;

namespace HospitalPlatform.Api.Features.Availability.Services;

public interface IAvailabilityService
{
    Task<List<AvailabilityPeriodResponse>> ListAsync(Guid userId, DateOnly date, CancellationToken cancellationToken);
    Task<AvailabilityPeriodResponse> CreateAsync(Guid userId, AvailabilityPeriodRequest request, CancellationToken cancellationToken);
    Task UpdateAsync(Guid userId, Guid id, AvailabilityPeriodRequest request, CancellationToken cancellationToken);
    Task DeleteAsync(Guid userId, Guid id, CancellationToken cancellationToken);
}
