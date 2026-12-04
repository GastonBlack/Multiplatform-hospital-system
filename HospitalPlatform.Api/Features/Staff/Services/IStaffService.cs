using HospitalPlatform.Api.Features.Users.DTOs;
using HospitalPlatform.Api.Infrastructure.Http;
using HospitalPlatform.Api.Features.Staff.DTOs;

namespace HospitalPlatform.Api.Features.Staff.Services;

public interface IStaffService
{
    Task<RegisterStaffResponse> RegisterAsync(RegisterStaffRequest request);
    Task<StaffDirectoryItem> GetByIdAsync(Guid staffId, CancellationToken cancellationToken);
    Task UpdateAsync(Guid staffId, UpdateEmployeeRequest request, CancellationToken cancellationToken);
    Task<PagedResponse<StaffDirectoryItem>> GetDirectoryAsync(StaffDirectoryQuery request, CancellationToken cancellationToken);
}
