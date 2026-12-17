using HospitalPlatform.Api.Features.MedicalSpecialties.Models;
using Microsoft.EntityFrameworkCore;

namespace HospitalPlatform.Api.Features.Doctors.Models;

[PrimaryKey(nameof(DoctorId), nameof(MedicalSpecialtyId))]
public class DoctorSpecialty
{
    public required Guid DoctorId { get; set; }
    public required Guid MedicalSpecialtyId { get; set; }

    public Doctor Doctor { get; set; } = null!;
    public MedicalSpecialty MedicalSpecialty { get; set; } = null!;
}
