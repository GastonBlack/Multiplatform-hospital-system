using HospitalPlatform.Api.Infrastructure.Http;

namespace HospitalPlatform.Api.Features.Doctors.DTOs;

public class DoctorDirectoryQuery : DirectoryQuery
{
    public string? MedicalLicenseNumber { get; set; }
}
