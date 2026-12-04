using HospitalPlatform.Api.Infrastructure.Http;
using HospitalPlatform.Api.Features.Staff.Models;
using System.ComponentModel.DataAnnotations;
using HospitalPlatform.Api.Features.Staff.DTOs;
using HospitalPlatform.Api.Features.Users.DTOs;
using HospitalPlatform.Api.Features.Users.Models;
using HospitalPlatform.Api.Features.Users.Services;
using HospitalPlatform.Api.Features.Users.Validation;
using HospitalPlatform.Api.Infrastructure.Middleware.Exceptions;
using HospitalPlatform.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace HospitalPlatform.Api.Features.Staff.Services;

public class StaffService : IStaffService
{
    // //////////////////////////////////////////
    // Dependencies
    // //////////////////////////////////////////
    private readonly HospitalDbContext _db;
    private readonly IPasswordHasher<User> _passwordHasher;
    private readonly IUserService _userService;

    public StaffService(HospitalDbContext db, IPasswordHasher<User> passwordHasher, IUserService userService)
    {
        _db = db;
        _passwordHasher = passwordHasher;
        _userService = userService;
    }

    // //////////////////////////////////////////
    // Registration
    // //////////////////////////////////////////
    public async Task<RegisterStaffResponse> RegisterAsync(RegisterStaffRequest request)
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
            ProfileType = ProfileType.Staff,
            AccountStatus = AccountStatus.Active,
            CreatedAt = now,
            UpdatedAt = now
        };
        user.PasswordHash = _passwordHasher.HashPassword(user, request.Password);

        await using var transaction = await _db.Database.BeginTransactionAsync();
        try
        {
            var employeeNumber = await _userService.RegisterEmployeeNumberAsync(user.Id);
            var staff = new Models.Staff
            {
                UserId = user.Id,
                EmployeeNumber = employeeNumber,
                StaffRole = request.StaffRole
            };
            _db.Users.Add(user);
            _db.Staff.Add(staff);
            await _db.SaveChangesAsync();
            await transaction.CommitAsync();

            return new RegisterStaffResponse
            {
                UserId = user.Id,
                StaffId = staff.Id,
                EmployeeNumber = staff.EmployeeNumber,
                StaffRole = staff.StaffRole.ToString(),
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

            throw;
        }
    }

    public async Task<StaffDirectoryItem> GetByIdAsync(Guid staffId, CancellationToken cancellationToken)
    {
        var result = await (from staff in _db.Staff.AsNoTracking()
                            join user in _db.Users.AsNoTracking() on staff.UserId equals user.Id
                            where staff.Id == staffId
                            select new StaffDirectoryItem
                            {
                                UserId = user.Id, StaffId = staff.Id,
                                FirstName = user.FirstName, LastName = user.LastName, Email = user.Email,
                                NationalIdentificationNumber = user.NationalIdentificationNumber,
                                EmployeeNumber = staff.EmployeeNumber, StaffRole = staff.StaffRole.ToString(),
                                AccountStatus = user.AccountStatus.ToString()
                            }).SingleOrDefaultAsync(cancellationToken);

        return result ?? throw new NotFoundException("Staff member was not found.");
    }

    public async Task UpdateAsync(Guid staffId, UpdateEmployeeRequest request, CancellationToken cancellationToken)
    {
        Validator.ValidateObject(request, new ValidationContext(request), validateAllProperties: true);
        var userId = await _db.Staff.Where(staff => staff.Id == staffId)
            .Select(staff => (Guid?)staff.UserId)
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException("Staff member was not found.");

        await _userService.UpdateEmployeeDetailsAsync(userId, request, cancellationToken);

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

            throw;
        }
    }

    public async Task<PagedResponse<StaffDirectoryItem>> GetDirectoryAsync(StaffDirectoryQuery request, CancellationToken cancellationToken)
    {
        var query = from staff in _db.Staff.AsNoTracking()
                    join user in _db.Users.AsNoTracking() on staff.UserId equals user.Id
                    select new { Staff = staff, User = user };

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
            query = query.Where(row => row.Staff.EmployeeNumber.ToLower().Contains(employeeNumber));
        }
        if (!string.IsNullOrWhiteSpace(request.StaffRole))
        {
            var role = Enum.Parse<StaffRole>(request.StaffRole.Trim());
            query = query.Where(row => row.Staff.StaffRole == role);
        }
        if (!string.IsNullOrWhiteSpace(request.AccountStatus))
        {
            var status = Enum.Parse<AccountStatus>(request.AccountStatus.Trim());
            query = query.Where(row => row.User.AccountStatus == status);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var offset = (request.Page - 1L) * request.PageSize;
        var items = offset >= totalCount ? [] : await query
            .OrderBy(row => row.User.LastName).ThenBy(row => row.User.FirstName).ThenBy(row => row.Staff.Id)
            .Skip((int)offset).Take(request.PageSize)
            .Select(row => new StaffDirectoryItem
            {
                UserId = row.User.Id, StaffId = row.Staff.Id,
                FirstName = row.User.FirstName, LastName = row.User.LastName, Email = row.User.Email,
                NationalIdentificationNumber = row.User.NationalIdentificationNumber,
                EmployeeNumber = row.Staff.EmployeeNumber, StaffRole = row.Staff.StaffRole.ToString(),
                AccountStatus = row.User.AccountStatus.ToString()
            }).ToListAsync(cancellationToken);

        return new PagedResponse<StaffDirectoryItem>
        {
            Items = items, Page = request.Page, PageSize = request.PageSize, TotalCount = totalCount
        };
    }
}
