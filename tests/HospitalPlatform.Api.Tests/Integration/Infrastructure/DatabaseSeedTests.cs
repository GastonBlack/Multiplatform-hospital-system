using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using HospitalPlatform.Api.Features.Authentication.DTOs;
using HospitalPlatform.Api.Features.Patients.DTOs;
using HospitalPlatform.Api.Features.Staff.Models;
using HospitalPlatform.Api.Features.Users.Models;
using HospitalPlatform.Api.Infrastructure.Persistence;
using HospitalPlatform.Api.Infrastructure.Persistence.Seeds;
using HospitalPlatform.Api.Tests.Shared.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HospitalPlatform.Api.Tests.Integration.Infrastructure;

public class DatabaseSeedTests : IAsyncLifetime
{
    private readonly HospitalApiFactory factory = new();

    public async ValueTask InitializeAsync() => await factory.InitializeAsync();

    public async ValueTask DisposeAsync() => await factory.DisposeAsync();

    [Fact]
    public async Task Seed_ConcurrentAndRepeatedRuns_PreserveOneAdministratorAndItsCredentials()
    {
        await Task.WhenAll(SeedAsync("FirstSeed1!"), SeedAsync("SecondSeed1!"));
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HospitalDbContext>();
        var user = await db.Users.SingleAsync();
        var staff = await db.Staff.SingleAsync();
        var number = await db.EmployeeNumbers.SingleAsync();
        Assert.Equal("Default", user.FirstName);
        Assert.Equal("Administrator", user.LastName);
        Assert.Equal("administrator0101@gmail.com", user.Email);
        Assert.Equal("90000001", user.NationalIdentificationNumber);
        Assert.Equal(ProfileType.Staff, user.ProfileType);
        Assert.Equal(AccountStatus.Active, user.AccountStatus);
        Assert.Equal(user.Id, staff.UserId);
        Assert.Equal(user.Id, number.UserId);
        Assert.Equal(StaffRole.Administrator, staff.StaffRole);
        Assert.Equal("EMP-000001", staff.EmployeeNumber);
        Assert.Equal(staff.EmployeeNumber, number.EmployeeNumber);
        Assert.Equal(TimeSpan.Zero, user.CreatedAt.Offset);
        Assert.Equal(user.CreatedAt, user.UpdatedAt);
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();
        var password = hasher.VerifyHashedPassword(user, user.PasswordHash, "FirstSeed1!") == PasswordVerificationResult.Success
            ? "FirstSeed1!" : "SecondSeed1!";
        Assert.Equal(PasswordVerificationResult.Success, hasher.VerifyHashedPassword(user, user.PasswordHash, password));
        Assert.NotEqual(password, user.PasswordHash);

        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        using var login = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest { NationalIdentificationNumber = user.NationalIdentificationNumber!, Password = password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var tokens = await login.Content.ReadFromJsonAsync<AuthenticationResponse>();
        Assert.NotNull(tokens);
        using var request = new HttpRequestMessage(HttpMethod.Get, "/__tests/authorization/administrator");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
        using var authorized = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, authorized.StatusCode);

        var originalHash = user.PasswordHash;
        user.Email = "existing-admin@example.com";
        user.AccountStatus = AccountStatus.Suspended;
        await db.SaveChangesAsync();
        await SeedAsync("Replace1!");
        await db.Entry(user).ReloadAsync();
        Assert.Equal("existing-admin@example.com", user.Email);
        Assert.Equal(AccountStatus.Suspended, user.AccountStatus);
        Assert.Equal(originalHash, user.PasswordHash);
        Assert.Equal(1, await db.Users.CountAsync());
        Assert.Equal(1, await db.Staff.CountAsync());
        Assert.Equal(1, await db.EmployeeNumbers.CountAsync());
    }

    [Fact]
    public async Task Seed_UsesSharedSequenceWithoutTruncatingEmployeeNumbers()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HospitalDbContext>();
        await db.Database.ExecuteSqlRawAsync("ALTER SEQUENCE \"EmployeeNumberSequence\" RESTART WITH 1000000");
        await SeedAsync("Initial1!");
        Assert.Equal("EMP-1000000", (await db.Staff.SingleAsync()).EmployeeNumber);
        Assert.Equal("EMP-1000000", (await db.EmployeeNumbers.SingleAsync()).EmployeeNumber);
    }

    [Fact]
    public async Task Seed_WithEmailAlreadyOwnedByPatient_RollsBackWithoutChangingThatAccount()
    {
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        using var registration = await client.PostAsJsonAsync("/api/patients/register", new RegisterPatientRequest
        {
            FirstName = "Ana", LastName = "Perez", Email = "administrator0101@gmail.com", Password = "Ab1!_?xy",
            NationalIdentificationNumber = "01234567", PhoneNumber = "+598 99 123 456", DateOfBirth = new DateOnly(2000, 1, 1)
        });
        Assert.Equal(HttpStatusCode.Created, registration.StatusCode);
        await Assert.ThrowsAsync<DbUpdateException>(() => SeedAsync("Initial1!"));

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HospitalDbContext>();
        Assert.Equal(ProfileType.Patient, (await db.Users.SingleAsync()).ProfileType);
        Assert.Equal(1, await db.Patients.CountAsync());
        Assert.Equal(0, await db.Staff.CountAsync());
        Assert.Equal(0, await db.EmployeeNumbers.CountAsync());
    }

    [Fact]
    public async Task Seed_WithPasswordRejectedByLogin_DoesNotCreateAccounts()
    {
        foreach (var password in new[] { "", "short", "this-password-is-too-long" })
            await Assert.ThrowsAnyAsync<ArgumentException>(() => SeedAsync(password));

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HospitalDbContext>();
        Assert.Equal(0, await db.Users.CountAsync());
        Assert.Equal(0, await db.Staff.CountAsync());
        Assert.Equal(0, await db.EmployeeNumbers.CountAsync());
    }

    [Fact]
    public async Task Seed_WithInvalidIdentification_DoesNotCreateAccounts()
    {
        foreach (var identification in new[] { "", "1234567", "123456789", "0.123.456-7", " 12345678" })
        {
            using var scope = factory.Services.CreateScope();
            await Assert.ThrowsAnyAsync<ArgumentException>(() => DatabaseSeed.SeedAsync(
                scope.ServiceProvider.GetRequiredService<HospitalDbContext>(),
                scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>(), "Initial1!", identification));
        }
        using var verification = factory.Services.CreateScope();
        var db = verification.ServiceProvider.GetRequiredService<HospitalDbContext>();
        Assert.Equal(0, await db.Users.CountAsync());
        Assert.Equal(0, await db.Staff.CountAsync());
        Assert.Equal(0, await db.EmployeeNumbers.CountAsync());
    }

    [Fact]
    public async Task Seed_WithTestData_CreatesAllProfilesAndAllowsLoginWithCurrentPermissions()
    {
        await SeedAsync("Initial1!");
        await SeedAsync("Initial1!", true, "TestPass1!");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HospitalDbContext>();
        Assert.Equal(99, await db.Users.CountAsync());
        Assert.Equal(32, await db.Doctors.CountAsync());
        Assert.Equal(34, await db.Staff.CountAsync());
        Assert.Equal(33, await db.Patients.CountAsync());
        Assert.Equal(66, await db.EmployeeNumbers.CountAsync());
        Assert.Equal(new[] { "Cardiology", "Dermatology", "Endocrinology", "Gastroenterology", "General Medicine", "Neurology", "Ophthalmology", "Pediatrics" }, await db.MedicalSpecialties
            .Where(specialty => specialty.IsActive).OrderBy(specialty => specialty.Name).Select(specialty => specialty.Name).ToArrayAsync());
        var assignments = await (
            from assignment in db.DoctorSpecialties
            join user in db.Users on assignment.Doctor.UserId equals user.Id
            orderby user.NationalIdentificationNumber, assignment.MedicalSpecialty.Name
            select user.NationalIdentificationNumber + ": " + assignment.MedicalSpecialty.Name
        ).ToArrayAsync();
        Assert.Equal(new[]
        {
            "80000001: Cardiology",
            "80100001: Cardiology",
            "80100001: General Medicine",
            "80100002: Dermatology",
            "80100003: Endocrinology",
            "80100004: Gastroenterology",
            "80100006: Neurology",
            "80100007: Ophthalmology",
            "80100008: Pediatrics"
        }, assignments);
        var patients = await db.Patients.Join(db.Users, patient => patient.UserId, user => user.Id, (patient, user) => new { Patient = patient, User = user }).ToListAsync();
        foreach (var patient in patients)
        {
            Assert.Equal(patient.User.AccountStatus != AccountStatus.PendingVerification, patient.Patient.IdentityVerifiedAt != null && patient.Patient.IdentityVerifiedByUserId != null);
            if (patient.Patient.IdentityVerifiedByUserId != null)
                Assert.Equal(StaffRole.Receptionist, (await db.Staff.SingleAsync(staff => staff.UserId == patient.Patient.IdentityVerifiedByUserId)).StaffRole);
        }

        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        var users = await db.Users.Where(user => user.Email.EndsWith("@example.test")).ToListAsync();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();
        foreach (var user in users)
        {
            Assert.NotEqual("TestPass1!", user.PasswordHash);
            Assert.Equal(PasswordVerificationResult.Success, hasher.VerifyHashedPassword(user, user.PasswordHash, "TestPass1!"));
            using var login = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest { NationalIdentificationNumber = user.NationalIdentificationNumber!, Password = "TestPass1!" });
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);
            var tokens = await login.Content.ReadFromJsonAsync<AuthenticationResponse>();
            Assert.NotNull(tokens);
            using var sessionRequest = new HttpRequestMessage(HttpMethod.Get, "/api/auth/session");
            sessionRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
            using var session = await client.SendAsync(sessionRequest);
            Assert.Equal(HttpStatusCode.OK, session.StatusCode);
            using var adminRequest = new HttpRequestMessage(HttpMethod.Get, "/api/staff");
            adminRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
            using var directory = await client.SendAsync(adminRequest);
            var isAdministrator = await db.Staff.AnyAsync(staff => staff.UserId == user.Id && staff.StaffRole == StaffRole.Administrator);
            Assert.Equal(isAdministrator && user.AccountStatus == AccountStatus.Active ? HttpStatusCode.OK : HttpStatusCode.Forbidden, directory.StatusCode);
        }
        Assert.Equal(98, users.Select(user => user.PasswordHash).Distinct().Count());

        var administratorToken = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest
        {
            NationalIdentificationNumber = "80000005", Password = "TestPass1!"
        });
        using (administratorToken)
        {
            var tokens = await administratorToken.Content.ReadFromJsonAsync<AuthenticationResponse>();
            Assert.NotNull(tokens);
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
        }
        foreach (var (resource, count) in new[] { ("doctors", 32), ("staff", 34) })
        {
            using var first = await client.GetAsync($"/api/{resource}");
            using var second = await client.GetAsync($"/api/{resource}?page=2");
            Assert.Equal(HttpStatusCode.OK, first.StatusCode);
            Assert.Equal(HttpStatusCode.OK, second.StatusCode);
            using var firstBody = System.Text.Json.JsonDocument.Parse(await first.Content.ReadAsStringAsync());
            using var secondBody = System.Text.Json.JsonDocument.Parse(await second.Content.ReadAsStringAsync());
            Assert.Equal(25, firstBody.RootElement.GetProperty("items").GetArrayLength());
            Assert.Equal(count - 25, secondBody.RootElement.GetProperty("items").GetArrayLength());
            Assert.Equal(count, secondBody.RootElement.GetProperty("totalCount").GetInt32());
            Assert.Equal(2, secondBody.RootElement.GetProperty("totalPages").GetInt32());
        }
    }

    [Fact]
    public async Task Seed_WithTestData_RepeatedAndConcurrentRunsPreserveExistingAccounts()
    {
        await SeedAsync("Initial1!", true, "TestPass1!");
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HospitalDbContext>();
        var administrator = await db.Users.SingleAsync(user => user.Email == "emma.administrator@example.test");
        var staff = await db.Staff.SingleAsync(profile => profile.UserId == administrator.Id);
        administrator.AccountStatus = AccountStatus.Suspended;
        staff.StaffRole = StaffRole.Receptionist;
        await db.SaveChangesAsync();
        var hashes = await db.Users.ToDictionaryAsync(user => user.Id, user => user.PasswordHash);
        var employeeNumbers = await db.EmployeeNumbers.ToDictionaryAsync(number => number.UserId, number => number.EmployeeNumber);

        await Task.WhenAll(SeedAsync("Replace1!", true, "Changed1!"), SeedAsync("Replace1!", true, "Changed2!"));
        await db.Entry(administrator).ReloadAsync();
        await db.Entry(staff).ReloadAsync();
        Assert.Equal(AccountStatus.Suspended, administrator.AccountStatus);
        Assert.Equal(StaffRole.Receptionist, staff.StaffRole);
        Assert.Equal(99, await db.Users.CountAsync());
        foreach (var user in await db.Users.AsNoTracking().ToListAsync())
            Assert.Equal(hashes[user.Id], user.PasswordHash);
        foreach (var number in await db.EmployeeNumbers.AsNoTracking().ToListAsync())
            Assert.Equal(employeeNumbers[number.UserId], number.EmployeeNumber);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("short")]
    [InlineData("this-password-is-too-long")]
    public async Task Seed_WithInvalidTestPassword_RollsBackTheWholeSeed(string? password)
    {
        await Assert.ThrowsAnyAsync<ArgumentException>(() => SeedAsync("Initial1!", true, password));
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HospitalDbContext>();
        Assert.Equal(0, await db.Users.CountAsync());
        Assert.Equal(0, await db.EmployeeNumbers.CountAsync());
    }

    [Fact]
    public async Task Seed_WithTestIdentificationCollision_RollsBackWithoutChangingExistingAccount()
    {
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        using var registration = await client.PostAsJsonAsync("/api/patients/register", new RegisterPatientRequest
        {
            FirstName = "Existing", LastName = "Patient", Email = "existing@example.test", Password = "Ab1!_?xy",
            NationalIdentificationNumber = "80000008", PhoneNumber = "+598 99 123 456", DateOfBirth = new DateOnly(2000, 1, 1)
        });
        Assert.Equal(HttpStatusCode.Created, registration.StatusCode);
        await Assert.ThrowsAsync<InvalidOperationException>(() => SeedAsync("Initial1!", true, "TestPass1!"));
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HospitalDbContext>();
        var user = await db.Users.SingleAsync();
        Assert.Equal("existing@example.test", user.Email);
        Assert.Equal(ProfileType.Patient, user.ProfileType);
        Assert.Equal(0, await db.Staff.CountAsync());
        Assert.Equal(0, await db.Doctors.CountAsync());
        Assert.Equal(0, await db.EmployeeNumbers.CountAsync());
    }

    private async Task SeedAsync(string password, bool includeTestData = false, string? testPassword = null)
    {
        using var scope = factory.Services.CreateScope();
        await DatabaseSeed.SeedAsync(
            scope.ServiceProvider.GetRequiredService<HospitalDbContext>(),
            scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>(), password, "90000001", includeTestData, testPassword);
    }
}
