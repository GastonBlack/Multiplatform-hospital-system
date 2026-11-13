using System.ComponentModel.DataAnnotations;
using HospitalPlatform.Api.Infrastructure.Http;

namespace HospitalPlatform.Api.Features.Staff.DTOs;

public class StaffDirectoryQuery : DirectoryQuery
{
    public string? StaffRole { get; set; }

    public override IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        foreach (var result in base.Validate(validationContext))
            yield return result;

        if (!string.IsNullOrWhiteSpace(StaffRole) && !Enum.GetNames<Models.StaffRole>().Contains(StaffRole.Trim()))
            yield return new ValidationResult("Staff role must be Receptionist or Administrator.", [nameof(StaffRole)]);
    }
}
