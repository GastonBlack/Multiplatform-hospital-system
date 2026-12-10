using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using HospitalPlatform.Api.Features.Authentication.DTOs;
using HospitalPlatform.Api.Features.Patients.DTOs;
using HospitalPlatform.Api.Features.Staff.Models;
using StaffMember = HospitalPlatform.Api.Features.Staff.Models.Staff;
using HospitalPlatform.Api.Features.Users.Models;
using HospitalPlatform.Api.Features.Users.Services;
using HospitalPlatform.Api.Infrastructure.Persistence;
using HospitalPlatform.Api.Tests.Shared.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace HospitalPlatform.Api.Tests.Integration.Features.Patients;

public class PatientProfileTests : IAsyncLifetime
{
    private readonly HospitalApiFactory factory = new();
    private HttpClient client = null!;

    public async ValueTask InitializeAsync()
    {
        await factory.InitializeAsync();
        client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
    }

    public async ValueTask DisposeAsync()
    {
        client?.Dispose();
        await factory.DisposeAsync();
    }

    [Fact]
    public async Task GetProfile_WithoutAuthentication_ReturnsUnauthorized()
    {
        using var response = await client.GetAsync("/api/patients/me");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData(AccountStatus.PendingVerification)]
    [InlineData(AccountStatus.Active)]
    [InlineData(AccountStatus.Suspended)]
    [InlineData(AccountStatus.Deactivated)]
    public async Task GetProfile_ReturnsOnlyCurrentPatientInEveryAccountStatus(AccountStatus status)
    {
        var request = new RegisterPatientRequest
        {
            FirstName = "Ana", LastName = "Perez", Email = "ana@example.com", Password = "Ab1!_?xy",
            NationalIdentificationNumber = "01234567", PhoneNumber = "+598 99 123 456", DateOfBirth = new DateOnly(2000, 1, 1)
        };
        using var registration = await client.PostAsJsonAsync("/api/patients/register", request);
        Assert.Equal(HttpStatusCode.Created, registration.StatusCode);

        request.FirstName = "Bruno";
        request.Email = "bruno@example.com";
        request.NationalIdentificationNumber = "87654321";
        using var otherRegistration = await client.PostAsJsonAsync("/api/patients/register", request);
        Assert.Equal(HttpStatusCode.Created, otherRegistration.StatusCode);

        var receptionist = await CreateStaffAsync(StaffRole.Receptionist);
        {
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<HospitalDbContext>();
            var user = await db.Users.SingleAsync(user => user.Email == "ana@example.com");
            var patient = await db.Patients.SingleAsync(patient => patient.UserId == user.Id);
            user.AccountStatus = status;
            if (status != AccountStatus.PendingVerification)
            {
                patient.IdentityVerifiedAt = DateTimeOffset.UtcNow;
                patient.IdentityVerifiedByUserId = receptionist.Id;
            }
            await db.SaveChangesAsync();
        }

        await AuthenticateAsync("01234567");
        using var response = await client.GetAsync("/api/patients/me");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var profile = await response.Content.ReadFromJsonAsync<GetPatientProfile>();
        Assert.NotNull(profile);
        Assert.Equal("Ana", profile.FirstName);
        Assert.Equal("Perez", profile.LastName);
        Assert.Equal("ana@example.com", profile.Email);
        Assert.Equal("01234567", profile.NationalIdentificationNumber);
        Assert.Equal(request.PhoneNumber, profile.PhoneNumber);
        Assert.Equal(request.DateOfBirth, profile.DateOfBirth);
        Assert.Equal(status.ToString(), profile.AccountStatus);

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(7, json.RootElement.EnumerateObject().Count());
        Assert.False(json.RootElement.TryGetProperty("password", out _));
        Assert.False(json.RootElement.TryGetProperty("passwordHash", out _));
    }

    [Theory]
    [InlineData(StaffRole.Receptionist)]
    [InlineData(StaffRole.Administrator)]
    public async Task GetProfile_WithStaffAccount_ReturnsForbidden(StaffRole role)
    {
        var staff = await CreateStaffAsync(role);
        await AuthenticateAsync(staff.NationalIdentificationNumber!);
        using var response = await client.GetAsync("/api/patients/me");
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [InlineData(null, AccountStatus.Active)]
    [InlineData("suspend", AccountStatus.Suspended)]
    [InlineData("deactivate", AccountStatus.Deactivated)]
    public async Task VerifyIdentity_RecordsReceptionistAndOnlyActivatesPendingPatient(string? blockAction, AccountStatus expectedStatus)
    {
        const string identification = "01234567";
        var patient = await RegisterPatientAsync(identification);
        var administrator = await CreateStaffAsync(StaffRole.Administrator);
        var receptionist = await CreateStaffAsync(StaffRole.Receptionist, "22222222");
        var verifyPath = $"/api/patients/{patient.PatientId}/verify-identity";
        var reactivatePath = $"/api/users/{patient.UserId}/reactivate";

        await AuthenticateAsync(administrator.NationalIdentificationNumber!);
        using var forbidden = await client.PostAsync(verifyPath, null);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        if (blockAction is not null)
        {
            using var blocked = await client.PostAsync($"/api/users/{patient.UserId}/{blockAction}", null);
            Assert.Equal(HttpStatusCode.NoContent, blocked.StatusCode);
            using var unverified = await client.PostAsync(reactivatePath, null);
            Assert.Equal(HttpStatusCode.Conflict, unverified.StatusCode);
        }

        await AuthenticateAsync(receptionist.NationalIdentificationNumber!);
        using var invalidLookup = await client.GetAsync("/api/patients/lookup?nationalIdentificationNumber=1234567");
        Assert.Equal(HttpStatusCode.BadRequest, invalidLookup.StatusCode);
        using var lookup = await client.GetAsync($"/api/patients/lookup?nationalIdentificationNumber={identification}");
        Assert.Equal(HttpStatusCode.OK, lookup.StatusCode);
        var match = await lookup.Content.ReadFromJsonAsync<PatientLookupResponse>();
        Assert.NotNull(match);
        Assert.Equal(patient.PatientId, match.PatientId);
        Assert.Equal(identification, match.NationalIdentificationNumber);
        Assert.Null(match.IdentityVerifiedAt);
        using var forbiddenReactivation = await client.PostAsync(reactivatePath, null);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenReactivation.StatusCode);

        var attempts = await Task.WhenAll(client.PostAsync(verifyPath, null), client.PostAsync(verifyPath, null));
        using var first = attempts[0];
        using var second = attempts[1];
        Assert.Single(attempts, response => response.StatusCode == HttpStatusCode.NoContent);
        Assert.Single(attempts, response => response.StatusCode == HttpStatusCode.Conflict);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HospitalDbContext>();
        var storedPatient = await db.Patients.SingleAsync(row => row.Id == patient.PatientId);
        Assert.Equal(receptionist.Id, storedPatient.IdentityVerifiedByUserId);
        Assert.NotNull(storedPatient.IdentityVerifiedAt);
        var storedUser = await db.Users.AsNoTracking().SingleAsync(row => row.Id == patient.UserId);
        Assert.Equal(expectedStatus, storedUser.AccountStatus);

        if (blockAction is not null)
        {
            await AuthenticateAsync(administrator.NationalIdentificationNumber!);
            using var reactivated = await client.PostAsync(reactivatePath, null);
            Assert.Equal(HttpStatusCode.NoContent, reactivated.StatusCode);
            Assert.Equal(AccountStatus.Active, await db.Users.Where(row => row.Id == patient.UserId).Select(row => row.AccountStatus).SingleAsync());
        }
    }

    [Theory]
    [InlineData("suspend", AccountStatus.Suspended, false)]
    [InlineData("deactivate", AccountStatus.Deactivated, false)]
    [InlineData("deactivate", AccountStatus.Deactivated, true)]
    public async Task BlockAndReactivate_RevokesExistingSessionsAndKeepsOwnAccountAccess(
        string blockAction, AccountStatus expectedStatus, bool suspendFirst)
    {
        var administrator = await CreateStaffAsync(StaffRole.Administrator);
        var target = await CreateStaffAsync(StaffRole.Administrator, "22222222");
        if (suspendFirst)
        {
            await AuthenticateAsync(administrator.NationalIdentificationNumber!);
            using var suspended = await client.PostAsync($"/api/users/{target.Id}/suspend", null);
            Assert.Equal(HttpStatusCode.NoContent, suspended.StatusCode);
        }
        var firstSession = await AuthenticateAsync(target.NationalIdentificationNumber!);
        var secondSession = await AuthenticateAsync(target.NationalIdentificationNumber!);

        await AuthenticateAsync(administrator.NationalIdentificationNumber!);
        using var transition = await client.PostAsync($"/api/users/{target.Id}/{blockAction}", null);
        Assert.Equal(HttpStatusCode.NoContent, transition.StatusCode);
        using var duplicate = await client.PostAsync($"/api/users/{target.Id}/{blockAction}", null);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);

        foreach (var session in new[] { firstSession, secondSession })
        {
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
            using var revoked = await client.GetAsync("/api/auth/session");
            Assert.Equal(HttpStatusCode.Unauthorized, revoked.StatusCode);
            using var refresh = await client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest { RefreshToken = session.RefreshToken });
            Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
        }

        var blockedSession = await AuthenticateAsync(target.NationalIdentificationNumber!);
        using var ownAccount = await client.GetAsync("/api/auth/session");
        Assert.Equal(HttpStatusCode.OK, ownAccount.StatusCode);
        var sessionStatus = await ownAccount.Content.ReadFromJsonAsync<CurrentSessionResponse>();
        Assert.NotNull(sessionStatus);
        Assert.Equal(expectedStatus, sessionStatus.AccountStatus);
        using var blocked = await client.PostAsync($"/api/users/{administrator.Id}/{blockAction}", null);
        Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);

        await AuthenticateAsync(administrator.NationalIdentificationNumber!);
        using var reactivation = await client.PostAsync($"/api/users/{target.Id}/reactivate", null);
        Assert.Equal(HttpStatusCode.NoContent, reactivation.StatusCode);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", firstSession.AccessToken);
        using var stillRevoked = await client.GetAsync("/api/auth/session");
        Assert.Equal(HttpStatusCode.Unauthorized, stillRevoked.StatusCode);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", blockedSession.AccessToken);
        using var restoredAccess = await client.GetAsync("/api/staff");
        Assert.Equal(HttpStatusCode.OK, restoredAccess.StatusCode);
    }

    private async Task<RegisterPatientResponse> RegisterPatientAsync(string identification)
    {
        using var response = await client.PostAsJsonAsync("/api/patients/register", new RegisterPatientRequest
        {
            FirstName = "Ana", LastName = "Perez", Email = "ana@example.com", Password = "Ab1!_?xy",
            NationalIdentificationNumber = identification, PhoneNumber = "+598 99 123 456", DateOfBirth = new DateOnly(2000, 1, 1)
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<RegisterPatientResponse>())!;
    }

    private async Task<AuthenticationResponse> AuthenticateAsync(string nationalIdentificationNumber)
    {
        using var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest { NationalIdentificationNumber = nationalIdentificationNumber, Password = "Ab1!_?xy" });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var tokens = await response.Content.ReadFromJsonAsync<AuthenticationResponse>();
        Assert.NotNull(tokens);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
        return tokens;
    }

    private async Task<User> CreateStaffAsync(StaffRole role, string identification = "11111111")
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HospitalDbContext>();
        var now = DateTimeOffset.UtcNow;
        var user = new User
        {
            FirstName = "Staff", LastName = "Test", Email = $"staff{identification}@example.com", NationalIdentificationNumber = identification, PasswordHash = string.Empty,
            ProfileType = ProfileType.Staff, AccountStatus = AccountStatus.Active, CreatedAt = now, UpdatedAt = now
        };
        user.PasswordHash = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>().HashPassword(user, "Ab1!_?xy");
        db.Users.Add(user);
        var employeeNumber = await scope.ServiceProvider.GetRequiredService<IUserService>().RegisterEmployeeNumberAsync(user.Id);
        db.Staff.Add(new StaffMember { UserId = user.Id, EmployeeNumber = employeeNumber, StaffRole = role });
        await db.SaveChangesAsync();
        return user;
    }
}
