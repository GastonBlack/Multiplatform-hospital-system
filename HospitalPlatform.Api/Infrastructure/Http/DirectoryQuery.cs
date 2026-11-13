using System.ComponentModel.DataAnnotations;

namespace HospitalPlatform.Api.Infrastructure.Http;

public class DirectoryQuery : IValidatableObject
{
    [Range(1, int.MaxValue)]
    public int Page { get; set; } = 1;

    [Range(1, 100)]
    public int PageSize { get; set; } = 25;

    public string? Name { get; set; }
    public string? Email { get; set; }
    public string? NationalIdentificationNumber { get; set; }
    public string? EmployeeNumber { get; set; }
    public string? AccountStatus { get; set; }

    public virtual IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!string.IsNullOrWhiteSpace(NationalIdentificationNumber) &&
            (NationalIdentificationNumber.Length != 8 || NationalIdentificationNumber.Any(character => character < '0' || character > '9')))
            yield return new ValidationResult("Identification number must contain exactly eight ASCII digits.", [nameof(NationalIdentificationNumber)]);

        if (!string.IsNullOrWhiteSpace(AccountStatus) && !Enum.GetNames<HospitalPlatform.Api.Features.Users.Models.AccountStatus>().Contains(AccountStatus.Trim()))
            yield return new ValidationResult("Account status must be PendingVerification, Active, Suspended, or Deactivated.", [nameof(AccountStatus)]);
    }
}
