using HospitalPlatform.Api.Features.Patients.DTOs;

namespace HospitalPlatform.Api.Features.Patients.Services;

public interface IPatientService
{
    Task<RegisterPatientResponse> RegisterAsync(RegisterPatientRequest request);
    Task<PatientLookupResponse> FindByIdentificationAsync(string nationalIdentificationNumber, CancellationToken cancellationToken);
    Task VerifyIdentityAsync(Guid receptionistId, Guid patientId, CancellationToken cancellationToken);
    Task<GetPatientProfile> GetPatientProfileAsync(Guid userId);
}
