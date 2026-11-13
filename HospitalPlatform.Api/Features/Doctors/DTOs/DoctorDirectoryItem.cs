namespace HospitalPlatform.Api.Features.Doctors.DTOs;

public class DoctorDirectoryItem
{
    public Guid UserId { get; set; }
    public Guid DoctorId { get; set; }
    public required string FirstName { get; set; }
    public required string LastName { get; set; }
    public required string Email { get; set; }
    public string? NationalIdentificationNumber { get; set; }
    public required string EmployeeNumber { get; set; }
    public required string MedicalLicenseNumber { get; set; }
    public required string AccountStatus { get; set; }
}
