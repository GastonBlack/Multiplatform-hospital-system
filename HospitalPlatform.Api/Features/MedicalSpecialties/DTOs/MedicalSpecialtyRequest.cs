using System.ComponentModel.DataAnnotations;

namespace HospitalPlatform.Api.Features.MedicalSpecialties.DTOs;

public record MedicalSpecialtyRequest([Required] string Name, [Required] bool? IsActive);

public record MedicalSpecialtyResponse(Guid Id, string Name, bool IsActive);
