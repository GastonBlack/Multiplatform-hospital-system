using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using HospitalPlatform.Api.Features.Users.Validation;

namespace HospitalPlatform.Api.Features.Users.DTOs;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public class UpdateEmployeeRequest : IValidatableObject
{
    [Required(ErrorMessage = "First name is required.")]
    [StringLength(120, MinimumLength = 2, ErrorMessage = "First name must be between 2 and 120 characters.")]
    public required string FirstName { get; set; }

    [Required(ErrorMessage = "Last name is required.")]
    [StringLength(120, MinimumLength = 2, ErrorMessage = "Last name must be between 2 and 120 characters.")]
    public required string LastName { get; set; }

    [Required(ErrorMessage = "Email is required.")]
    [StringLength(150, ErrorMessage = "Email cannot exceed 150 characters.")]
    public required string Email { get; set; }

    [NationalIdentificationNumber]
    public required string? NationalIdentificationNumber { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!EmailNormalizer.TryNormalize(Email, out _))
            yield return new ValidationResult("Email must be a valid email address.", [nameof(Email)]);

        if (NationalIdentificationNumber is "")
            yield return new ValidationResult("Identification number must contain exactly eight digits, without spaces, dots or hyphens.", [nameof(NationalIdentificationNumber)]);
    }
}
