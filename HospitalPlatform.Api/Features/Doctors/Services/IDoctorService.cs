using HospitalPlatform.Api.Infrastructure.Http;
using HospitalPlatform.Api.Features.MedicalSpecialties.DTOs;
using HospitalPlatform.Api.Features.Doctors.DTOs;

namespace HospitalPlatform.Api.Features.Doctors.Services;

public interface IDoctorService
{
    Task<List<MedicalSpecialtyResponse>> ListSpecialtiesAsync(Guid doctorId, CancellationToken cancellationToken);
    Task AssignSpecialtyAsync(Guid doctorId, Guid specialtyId, CancellationToken cancellationToken);
    Task RemoveSpecialtyAsync(Guid doctorId, Guid specialtyId, CancellationToken cancellationToken);
    Task<RegisterDoctorResponse> RegisterAsync(RegisterDoctorRequest request);
    Task<DoctorDirectoryItem> GetByIdAsync(Guid doctorId, CancellationToken cancellationToken);
    Task UpdateAsync(Guid doctorId, UpdateDoctorRequest request, CancellationToken cancellationToken);
    Task<PagedResponse<DoctorDirectoryItem>> GetDirectoryAsync(DoctorDirectoryQuery request, CancellationToken cancellationToken);
}
