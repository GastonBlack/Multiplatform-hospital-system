namespace HospitalPlatform.Api.Features.Staff.DTOs;

public class StaffDirectoryItem
{
    public Guid UserId { get; set; }
    public Guid StaffId { get; set; }
    public required string FirstName { get; set; }
    public required string LastName { get; set; }
    public required string Email { get; set; }
    public string? NationalIdentificationNumber { get; set; }
    public required string EmployeeNumber { get; set; }
    public required string StaffRole { get; set; }
    public required string AccountStatus { get; set; }
}
