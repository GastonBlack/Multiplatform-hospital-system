using HospitalPlatform.Api.Features.Patients.DTOs;

namespace HospitalPlatform.Api.Features.Patients.Services;

public interface IPatientService
{
    Task<RegisterPatientResponse> RegisterAsync(RegisterPatientRequest request);
    Task<GetPatientProfile> GetPatientProfileAsync(Guid userId);
}
