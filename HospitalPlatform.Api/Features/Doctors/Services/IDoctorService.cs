using HospitalPlatform.Api.Infrastructure.Http;
using HospitalPlatform.Api.Features.Doctors.DTOs;

namespace HospitalPlatform.Api.Features.Doctors.Services;

public interface IDoctorService
{
    Task<RegisterDoctorResponse> RegisterAsync(RegisterDoctorRequest request);
    Task<PagedResponse<DoctorDirectoryItem>> GetDirectoryAsync(DoctorDirectoryQuery request, CancellationToken cancellationToken);
}
