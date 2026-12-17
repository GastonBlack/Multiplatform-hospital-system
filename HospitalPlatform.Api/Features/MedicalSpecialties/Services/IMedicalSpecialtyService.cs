using HospitalPlatform.Api.Features.MedicalSpecialties.DTOs;

namespace HospitalPlatform.Api.Features.MedicalSpecialties.Services;

public interface IMedicalSpecialtyService
{
    Task LockForAssignmentAsync(Guid id, CancellationToken cancellationToken);
    Task<List<MedicalSpecialtyResponse>> ListAsync(bool includeInactive, CancellationToken cancellationToken);
    Task<MedicalSpecialtyResponse> CreateAsync(MedicalSpecialtyRequest request, CancellationToken cancellationToken);
    Task UpdateAsync(Guid id, MedicalSpecialtyRequest request, CancellationToken cancellationToken);
}
