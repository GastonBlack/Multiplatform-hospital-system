using System.ComponentModel.DataAnnotations;
using HospitalPlatform.Api.Features.Patients.DTOs;
using HospitalPlatform.Api.Features.Patients.Models;
using HospitalPlatform.Api.Features.Users.Models;
using HospitalPlatform.Api.Features.Users.Services;
using HospitalPlatform.Api.Features.Users.Validation;
using HospitalPlatform.Api.Infrastructure.Middleware.Exceptions;
using HospitalPlatform.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace HospitalPlatform.Api.Features.Patients.Services;

public class PatientService : IPatientService
{
    // //////////////////////////////////////////
    // Dependencies
    // //////////////////////////////////////////
    private readonly HospitalDbContext _db;
    private readonly IPasswordHasher<User> _passwordHasher;

    private readonly IUserService _users;

    public PatientService(HospitalDbContext db, IPasswordHasher<User> passwordHasher, IUserService users)
    {
        _db = db;
        _passwordHasher = passwordHasher;
        _users = users;
    }

    // //////////////////////////////////////////
    // Registration
    // //////////////////////////////////////////
    public async Task<RegisterPatientResponse> RegisterAsync(RegisterPatientRequest request)
    {
        Validator.ValidateObject(request, new ValidationContext(request), validateAllProperties: true);
        EmailNormalizer.TryNormalize(request.Email, out var normalizedEmail);

        var now = DateTimeOffset.UtcNow;
        var user = new User
        {
            FirstName = request.FirstName,
            LastName = request.LastName,
            Email = normalizedEmail,
            NationalIdentificationNumber = request.NationalIdentificationNumber,
            PasswordHash = string.Empty,
            ProfileType = ProfileType.Patient,
            AccountStatus = AccountStatus.PendingVerification,
            CreatedAt = now,
            UpdatedAt = now
        };
        user.PasswordHash = _passwordHasher.HashPassword(user, request.Password);

        var patient = new Patient
        {
            UserId = user.Id,
            PhoneNumber = request.PhoneNumber,
            DateOfBirth = request.DateOfBirth
        };

        await using var transaction = await _db.Database.BeginTransactionAsync();
        try
        {
            _db.Users.Add(user);
            _db.Patients.Add(patient);
            await _db.SaveChangesAsync();
            await transaction.CommitAsync();
        }
        catch (DbUpdateException exception)
        {
            var databaseError = exception.InnerException as PostgresException;

            if (databaseError == null || databaseError.SqlState != PostgresErrorCodes.UniqueViolation)
                throw;

            if (databaseError.ConstraintName == "IX_Users_Email")
                throw new ConflictException("Email is already registered.");

            if (databaseError.ConstraintName == "IX_Users_NationalIdentificationNumber")
                throw new ConflictException("Identification number is already registered.");

            throw;
        }

        return new RegisterPatientResponse
        {
            UserId = user.Id,
            PatientId = patient.Id,
            AccountStatus = user.AccountStatus
        };
    }


    public async Task<PatientLookupResponse> FindByIdentificationAsync(string nationalIdentificationNumber, CancellationToken cancellationToken)
    {
        var result = await (
            from patient in _db.Patients
            join user in _db.Users on patient.UserId equals user.Id
            where user.NationalIdentificationNumber == nationalIdentificationNumber
            select new PatientLookupResponse(
                patient.Id, user.Id, user.FirstName, user.LastName, user.NationalIdentificationNumber!,
                user.AccountStatus, patient.IdentityVerifiedAt)
        ).SingleOrDefaultAsync(cancellationToken);

        return result ?? throw new NotFoundException("Patient not found.");
    }

    public async Task VerifyIdentityAsync(Guid receptionistId, Guid patientId, CancellationToken cancellationToken)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        var userId = await _db.Patients.Where(patient => patient.Id == patientId)
            .Select(patient => (Guid?)patient.UserId).SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Patient not found.");

        var now = DateTimeOffset.UtcNow;
        await _users.ActivateVerifiedPatientAsync(receptionistId, userId, now, cancellationToken);
        var patient = await _db.Patients.SingleAsync(patient => patient.Id == patientId, cancellationToken);
        if (patient.IdentityVerifiedAt != null)
            throw new ConflictException("The patient's identity has already been verified.");

        patient.IdentityVerifiedAt = now;
        patient.IdentityVerifiedByUserId = receptionistId;
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<GetPatientProfile> GetPatientProfileAsync(Guid userId)
    {
        var patientProfile = await(
            from patient in _db.Patients
            join user in _db.Users on patient.UserId equals user.Id
            where patient.UserId == userId
            select new GetPatientProfile
            {
                FirstName = user.FirstName,
                LastName = user.LastName,
                Email = user.Email,
                NationalIdentificationNumber = user.NationalIdentificationNumber!,
                PhoneNumber = patient.PhoneNumber,
                DateOfBirth = patient.DateOfBirth,
                AccountStatus = user.AccountStatus.ToString()
            }
        ).SingleOrDefaultAsync();

        return patientProfile ?? throw new NotFoundException("Patient not found.");
    }
}
