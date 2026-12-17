namespace HospitalPlatform.Api.Features.MedicalSpecialties.Models;

public class MedicalSpecialty
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Name { get; set; }
    public bool IsActive { get; set; } = true;
}
