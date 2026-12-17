using HospitalPlatform.Api.Features.Appointments.Services;
using HospitalPlatform.Api.Infrastructure.Http;
using System.ComponentModel.DataAnnotations;
using HospitalPlatform.Api.Features.Doctors.DTOs;
using HospitalPlatform.Api.Features.Doctors.Models;
using HospitalPlatform.Api.Features.MedicalSpecialties.DTOs;
using HospitalPlatform.Api.Features.MedicalSpecialties.Services;
using HospitalPlatform.Api.Features.Users.Models;
using HospitalPlatform.Api.Features.Users.Services;
using HospitalPlatform.Api.Features.Users.Validation;
using HospitalPlatform.Api.Infrastructure.Middleware.Exceptions;
using HospitalPlatform.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace HospitalPlatform.Api.Features.Doctors.Services;

public class DoctorService : IDoctorService
{
    // //////////////////////////////////////////
    // Dependencies
    // //////////////////////////////////////////
    private readonly HospitalDbContext _db;
    private readonly IPasswordHasher<User> _passwordHasher;
    private readonly IUserService _userService;

    private readonly IMedicalSpecialtyService _specialties;
    private readonly IAppointmentService _appointments;

    public DoctorService(HospitalDbContext db, IPasswordHasher<User> passwordHasher, IUserService userService,
        IMedicalSpecialtyService specialties, IAppointmentService appointments)
    {
        _db = db;
        _passwordHasher = passwordHasher;
        _userService = userService;
        _specialties = specialties;
        _appointments = appointments;
    }

    // //////////////////////////////////////////
    // Specialty assignments
    // //////////////////////////////////////////
    public async Task<List<MedicalSpecialtyResponse>> ListSpecialtiesAsync(Guid doctorId, CancellationToken cancellationToken)
    {
        if (!await _db.Doctors.AnyAsync(doctor => doctor.Id == doctorId, cancellationToken))
            throw new NotFoundException("Doctor not found.");

        return await _db.DoctorSpecialties.AsNoTracking()
            .Where(assignment => assignment.DoctorId == doctorId)
            .OrderBy(assignment => assignment.MedicalSpecialty.Name)
            .ThenBy(assignment => assignment.MedicalSpecialtyId)
            .Select(assignment => new MedicalSpecialtyResponse(
                assignment.MedicalSpecialtyId, assignment.MedicalSpecialty.Name, assignment.MedicalSpecialty.IsActive))
            .ToListAsync(cancellationToken);
    }

    public async Task AssignSpecialtyAsync(Guid doctorId, Guid specialtyId, CancellationToken cancellationToken)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        await LockSpecialtyAssignmentAsync(doctorId, specialtyId, cancellationToken);

        if (!await _db.DoctorSpecialties.AnyAsync(
                assignment => assignment.DoctorId == doctorId && assignment.MedicalSpecialtyId == specialtyId, cancellationToken))
        {
            _db.DoctorSpecialties.Add(new DoctorSpecialty { DoctorId = doctorId, MedicalSpecialtyId = specialtyId });
            await _db.SaveChangesAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
    }

    public async Task RemoveSpecialtyAsync(Guid doctorId, Guid specialtyId, CancellationToken cancellationToken)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        await LockSpecialtyAssignmentAsync(doctorId, specialtyId, cancellationToken);

        if (await _appointments.HasFutureScheduledForSpecialtyAsync(doctorId, specialtyId, cancellationToken))
            throw new ConflictException("Cancel future scheduled appointments for this specialty before removing the assignment.");

        await _db.DoctorSpecialties
            .Where(assignment => assignment.DoctorId == doctorId && assignment.MedicalSpecialtyId == specialtyId)
            .ExecuteDeleteAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);
    }

    private async Task LockSpecialtyAssignmentAsync(Guid doctorId, Guid specialtyId, CancellationToken cancellationToken)
    {
        await _specialties.LockForAssignmentAsync(specialtyId, cancellationToken);
        var doctor = await _db.Doctors.FromSqlInterpolated(
            $"SELECT * FROM \"Doctors\" WHERE \"Id\" = {doctorId} FOR UPDATE")
            .AsNoTracking().SingleOrDefaultAsync(cancellationToken);

        if (doctor is null)
            throw new NotFoundException("Doctor not found.");
    }

    // //////////////////////////////////////////
    // Registration
    // //////////////////////////////////////////
    public async Task<RegisterDoctorResponse> RegisterAsync(RegisterDoctorRequest request)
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
            ProfileType = ProfileType.Doctor,
            AccountStatus = AccountStatus.Active,
            CreatedAt = now,
            UpdatedAt = now
        };
        user.PasswordHash = _passwordHasher.HashPassword(user, request.Password);

        await using var transaction = await _db.Database.BeginTransactionAsync();
        try
        {
            var employeeNumber = await _userService.RegisterEmployeeNumberAsync(user.Id);
            var doctor = new Doctor
            {
                UserId = user.Id,
                EmployeeNumber = employeeNumber,
                MedicalLicenseNumber = request.MedicalLicenseNumber.Trim()
            };
            _db.Users.Add(user);
            _db.Doctors.Add(doctor);
            await _db.SaveChangesAsync();
            await transaction.CommitAsync();

            return new RegisterDoctorResponse
            {
                UserId = user.Id,
                DoctorId = doctor.Id,
                EmployeeNumber = doctor.EmployeeNumber,
                MedicalLicenseNumber = doctor.MedicalLicenseNumber,
                AccountStatus = user.AccountStatus.ToString()
            };
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation
        } databaseError)
        {
            if (databaseError.ConstraintName == "IX_Users_Email")
                throw new ConflictException("Email is already registered.");

            if (databaseError.ConstraintName == "IX_Users_NationalIdentificationNumber")
                throw new ConflictException("Identification number is already registered.");

            if (databaseError.ConstraintName == "IX_Doctors_MedicalLicenseNumber")
                throw new ConflictException("Medical license number is already registered.");

            throw;
        }
    }

    public async Task<DoctorDirectoryItem> GetByIdAsync(Guid doctorId, CancellationToken cancellationToken)
    {
        var result = await (from doctor in _db.Doctors.AsNoTracking()
                            join user in _db.Users.AsNoTracking() on doctor.UserId equals user.Id
                            where doctor.Id == doctorId
                            select new DoctorDirectoryItem
                            {
                                UserId = user.Id, DoctorId = doctor.Id,
                                FirstName = user.FirstName, LastName = user.LastName, Email = user.Email,
                                NationalIdentificationNumber = user.NationalIdentificationNumber,
                                EmployeeNumber = doctor.EmployeeNumber, MedicalLicenseNumber = doctor.MedicalLicenseNumber,
                                AccountStatus = user.AccountStatus.ToString()
                            }).SingleOrDefaultAsync(cancellationToken);

        return result ?? throw new NotFoundException("Doctor was not found.");
    }

    public async Task UpdateAsync(Guid doctorId, UpdateDoctorRequest request, CancellationToken cancellationToken)
    {
        Validator.ValidateObject(request, new ValidationContext(request), validateAllProperties: true);
        var doctor = await _db.Doctors.SingleOrDefaultAsync(doctor => doctor.Id == doctorId, cancellationToken)
            ?? throw new NotFoundException("Doctor was not found.");

        await _userService.UpdateEmployeeDetailsAsync(doctor.UserId, request, cancellationToken);
        doctor.MedicalLicenseNumber = request.MedicalLicenseNumber.Trim();

        try
        {
            await _db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation
        } databaseError)
        {
            if (databaseError.ConstraintName == "IX_Users_Email")
                throw new ConflictException("Email is already registered.");

            if (databaseError.ConstraintName == "IX_Users_NationalIdentificationNumber")
                throw new ConflictException("Identification number is already registered.");

            if (databaseError.ConstraintName == "IX_Doctors_MedicalLicenseNumber")
                throw new ConflictException("Medical license number is already registered.");

            throw;
        }
    }

    public async Task<PagedResponse<DoctorDirectoryItem>> GetDirectoryAsync(DoctorDirectoryQuery request, CancellationToken cancellationToken)
    {
        var query = from doctor in _db.Doctors.AsNoTracking()
                    join user in _db.Users.AsNoTracking() on doctor.UserId equals user.Id
                    select new { Doctor = doctor, User = user };

        if (!string.IsNullOrWhiteSpace(request.Name))
        {
            var name = request.Name.Trim().ToLowerInvariant();
            query = query.Where(row => row.User.FirstName.ToLower().Contains(name) || row.User.LastName.ToLower().Contains(name) ||
                (row.User.FirstName + " " + row.User.LastName).ToLower().Contains(name));
        }
        if (!string.IsNullOrWhiteSpace(request.Email))
        {
            var email = request.Email.Trim().ToLowerInvariant();
            query = query.Where(row => row.User.Email.ToLower().Contains(email));
        }
        if (!string.IsNullOrWhiteSpace(request.NationalIdentificationNumber))
            query = query.Where(row => row.User.NationalIdentificationNumber == request.NationalIdentificationNumber);
        if (!string.IsNullOrWhiteSpace(request.EmployeeNumber))
        {
            var employeeNumber = request.EmployeeNumber.Trim().ToLowerInvariant();
            query = query.Where(row => row.Doctor.EmployeeNumber.ToLower().Contains(employeeNumber));
        }
        if (!string.IsNullOrWhiteSpace(request.MedicalLicenseNumber))
        {
            var license = request.MedicalLicenseNumber.Trim().ToLowerInvariant();
            query = query.Where(row => row.Doctor.MedicalLicenseNumber.ToLower().Contains(license));
        }
        if (!string.IsNullOrWhiteSpace(request.AccountStatus))
        {
            var status = Enum.Parse<AccountStatus>(request.AccountStatus.Trim());
            query = query.Where(row => row.User.AccountStatus == status);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var offset = (request.Page - 1L) * request.PageSize;
        var items = offset >= totalCount ? [] : await query
            .OrderBy(row => row.User.LastName).ThenBy(row => row.User.FirstName).ThenBy(row => row.Doctor.Id)
            .Skip((int)offset).Take(request.PageSize)
            .Select(row => new DoctorDirectoryItem
            {
                UserId = row.User.Id, DoctorId = row.Doctor.Id,
                FirstName = row.User.FirstName, LastName = row.User.LastName, Email = row.User.Email,
                NationalIdentificationNumber = row.User.NationalIdentificationNumber,
                EmployeeNumber = row.Doctor.EmployeeNumber, MedicalLicenseNumber = row.Doctor.MedicalLicenseNumber,
                AccountStatus = row.User.AccountStatus.ToString()
            }).ToListAsync(cancellationToken);

        return new PagedResponse<DoctorDirectoryItem>
        {
            Items = items, Page = request.Page, PageSize = request.PageSize, TotalCount = totalCount
        };
    }
}
