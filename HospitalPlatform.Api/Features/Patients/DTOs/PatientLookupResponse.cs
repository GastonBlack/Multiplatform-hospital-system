using HospitalPlatform.Api.Features.Users.Models;

namespace HospitalPlatform.Api.Features.Patients.DTOs;

public record PatientLookupResponse(
    Guid PatientId,
    Guid UserId,
    string FirstName,
    string LastName,
    string NationalIdentificationNumber,
    AccountStatus AccountStatus,
    DateTimeOffset? IdentityVerifiedAt);
