using System.ComponentModel.DataAnnotations;
using System.Globalization;
using HospitalPlatform.Api.Features.Authentication.Services;
using HospitalPlatform.Api.Features.Staff.Models;
using HospitalPlatform.Api.Features.Users.Models;
using HospitalPlatform.Api.Features.Users.DTOs;
using HospitalPlatform.Api.Features.Users.Validation;
using HospitalPlatform.Api.Infrastructure.Middleware.Exceptions;
using HospitalPlatform.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HospitalPlatform.Api.Features.Users.Services;

public class UserService : IUserService
{
    private readonly HospitalDbContext _db;

    private readonly IAuthenticationService _authentication;

    public UserService(HospitalDbContext db, IAuthenticationService authentication)
    {
        _db = db;
        _authentication = authentication;
    }

    public Task SuspendAsync(Guid actorId, Guid userId, CancellationToken cancellationToken)
    {
        return BlockAccountAsync(actorId, userId, AccountStatus.Suspended, cancellationToken);
    }

    public Task DeactivateAsync(Guid actorId, Guid userId, CancellationToken cancellationToken)
    {
        return BlockAccountAsync(actorId, userId, AccountStatus.Deactivated, cancellationToken);
    }

    private async Task BlockAccountAsync(Guid actorId, Guid userId, AccountStatus status, CancellationToken cancellationToken)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        var user = await LockAccountForChangeAsync(actorId, userId, StaffRole.Administrator, cancellationToken);
        if (user.AccountStatus == status)
            throw new ConflictException(status == AccountStatus.Suspended
                ? "The account cannot be suspended from its current status."
                : "The account is already deactivated.");

        var now = DateTimeOffset.UtcNow;
        user.AccountStatus = status;
        user.UpdatedAt = now;
        await _authentication.RevokeUserSessionsAsync(userId, now, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task ReactivateAsync(Guid actorId, Guid userId, CancellationToken cancellationToken)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        var user = await LockAccountForChangeAsync(actorId, userId, StaffRole.Administrator, cancellationToken);
        if (user.AccountStatus is not (AccountStatus.Suspended or AccountStatus.Deactivated))
            throw new ConflictException("The account cannot be reactivated from its current status.");

        if (user.ProfileType == ProfileType.Patient && !await _db.Patients.AnyAsync(
                patient => patient.UserId == userId && patient.IdentityVerifiedAt != null, cancellationToken))
            throw new ConflictException("The patient's identity must be verified before reactivation.");

        user.AccountStatus = AccountStatus.Active;
        user.UpdatedAt = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task ActivateVerifiedPatientAsync(Guid receptionistId, Guid userId, DateTimeOffset verifiedAt, CancellationToken cancellationToken)
    {
        var user = await LockAccountForChangeAsync(receptionistId, userId, StaffRole.Receptionist, cancellationToken);
        if (user.AccountStatus == AccountStatus.PendingVerification)
        {
            user.AccountStatus = AccountStatus.Active;
            user.UpdatedAt = verifiedAt;
        }
    }

    private async Task<User> LockAccountForChangeAsync(Guid actorId, Guid userId, StaffRole role, CancellationToken cancellationToken)
    {
        var users = await _db.Users.FromSqlInterpolated(
            $"SELECT * FROM \"Users\" WHERE \"Id\" IN ({actorId}, {userId}) ORDER BY \"Id\" FOR UPDATE")
            .ToListAsync(cancellationToken);
        var actor = users.SingleOrDefault(user => user.Id == actorId);
        if (actor?.AccountStatus != AccountStatus.Active || actor.ProfileType != ProfileType.Staff)
            throw new ForbiddenException("An active account with the required role is required.");

        var staff = await _db.Staff.FromSqlInterpolated(
            $"SELECT * FROM \"Staff\" WHERE \"UserId\" = {actorId} FOR SHARE")
            .AsNoTracking().SingleOrDefaultAsync(cancellationToken);
        if (staff?.StaffRole != role)
            throw new ForbiddenException("An active account with the required role is required.");

        return users.SingleOrDefault(user => user.Id == userId)
            ?? throw new NotFoundException("User not found.");
    }

    public async Task<GetUserProfile> GetProfileAsync(Guid userId)
    {
        var profile = await _db.Users.Where(user => user.Id == userId)
            .Select(user => new GetUserProfile
            {
                UserId = user.Id,
                FirstName = user.FirstName,
                LastName = user.LastName,
                Email = user.Email,
                ProfileType = user.ProfileType.ToString(),
                AccountStatus = user.AccountStatus.ToString()
            }).SingleOrDefaultAsync();

        return profile ?? throw new NotFoundException("User not found.");
    }

    public async Task UpdateEmployeeDetailsAsync(Guid userId, UpdateEmployeeRequest request, CancellationToken cancellationToken)
    {
        var user = await _db.Users.SingleAsync(user => user.Id == userId, cancellationToken);
        if (request.NationalIdentificationNumber is null && user.NationalIdentificationNumber is not null)
            throw new ValidationException("An existing identification number cannot be removed.");

        EmailNormalizer.TryNormalize(request.Email, out var normalizedEmail);
        user.FirstName = request.FirstName;
        user.LastName = request.LastName;
        user.Email = normalizedEmail;
        user.NationalIdentificationNumber = request.NationalIdentificationNumber;
        user.UpdatedAt = DateTimeOffset.UtcNow;
    }

    public Task<string> RegisterEmployeeNumberAsync(Guid userId) => RegisterEmployeeNumberAsync(_db, userId);

    internal static async Task<string> RegisterEmployeeNumberAsync(HospitalDbContext db, Guid userId)
    {
        var number = await db.Database.SqlQueryRaw<long>(
            "SELECT nextval('\"EmployeeNumberSequence\"') AS \"Value\"").SingleAsync();
        var employeeNumber = "EMP-" + number.ToString("D6", CultureInfo.InvariantCulture);
        db.EmployeeNumbers.Add(new EmployeeNumberRegistration { UserId = userId, EmployeeNumber = employeeNumber });
        return employeeNumber;
    }
}
