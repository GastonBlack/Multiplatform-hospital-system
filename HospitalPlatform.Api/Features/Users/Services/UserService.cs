using System.Globalization;
using HospitalPlatform.Api.Features.Users.Models;
using HospitalPlatform.Api.Features.Users.DTOs;
using HospitalPlatform.Api.Infrastructure.Middleware.Exceptions;
using HospitalPlatform.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HospitalPlatform.Api.Features.Users.Services;

public class UserService : IUserService
{
    private readonly HospitalDbContext _db;

    public UserService(HospitalDbContext db)
    {
        _db = db;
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

    public async Task<string> RegisterEmployeeNumberAsync(Guid userId)
    {
        var number = await _db.Database.SqlQueryRaw<long>(
            "SELECT nextval('\"EmployeeNumberSequence\"') AS \"Value\"").SingleAsync();
        var employeeNumber = "EMP-" + number.ToString("D6", CultureInfo.InvariantCulture);
        _db.EmployeeNumbers.Add(new EmployeeNumberRegistration { UserId = userId, EmployeeNumber = employeeNumber });
        return employeeNumber;
    }
}
