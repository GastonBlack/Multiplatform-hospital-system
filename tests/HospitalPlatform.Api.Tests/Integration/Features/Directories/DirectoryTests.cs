using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using HospitalPlatform.Api.Features.Authentication.DTOs;
using HospitalPlatform.Api.Features.Authentication.Settings;
using HospitalPlatform.Api.Features.Doctors.Models;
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
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using StaffMember = HospitalPlatform.Api.Features.Staff.Models.Staff;

namespace HospitalPlatform.Api.Tests.Integration.Features.Directories;

public class DirectoryTests : IAsyncLifetime
{
    private const string Password = "Ab1!_?xy";
    private readonly HospitalApiFactory _factory = new();
    private HttpClient _client = null!;
    private string _token = string.Empty;
    private Guid _administratorId;

    public async ValueTask InitializeAsync()
    {
        await _factory.InitializeAsync();
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HospitalDbContext>();
        await DatabaseSeed.SeedAsync(db, scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>(), Password, "90000001");
        _administratorId = await db.Users.Select(user => user.Id).SingleAsync();
        await AddEmployeeAsync(ProfileType.Doctor, 1, "Ana", "Perez", "01234567");
        await AddEmployeeAsync(ProfileType.Doctor, 2, "Zoe", "Zulu", null, AccountStatus.Suspended);
        await AddEmployeeAsync(ProfileType.Staff, 3, "Ana", "Perez", "01234568");
        await AddEmployeeAsync(ProfileType.Staff, 4, "Zoe", "Zulu", null, AccountStatus.Deactivated);
        _token = await LoginAsync("90000001");
    }

    public async ValueTask DisposeAsync()
    {
        _client?.Dispose();
        await _factory.DisposeAsync();
    }

    private async Task AddEmployeeAsync(ProfileType profile, int number, string firstName, string lastName, string? identification, AccountStatus status = AccountStatus.Active)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HospitalDbContext>();
        var user = new User
        {
            FirstName = firstName, LastName = lastName, Email = $"employee{number}@example.com",
            NationalIdentificationNumber = identification, PasswordHash = string.Empty,
            ProfileType = profile, AccountStatus = status, CreatedAt = DateTimeOffset.UtcNow, UpdatedAt = DateTimeOffset.UtcNow
        };
        user.PasswordHash = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>().HashPassword(user, Password);
        var employeeNumber = $"EMP-{number + 100:000000}";
        db.Users.Add(user);
        db.EmployeeNumbers.Add(new EmployeeNumberRegistration { UserId = user.Id, EmployeeNumber = employeeNumber });
        if (profile == ProfileType.Doctor)
            db.Doctors.Add(new Doctor { UserId = user.Id, EmployeeNumber = employeeNumber, MedicalLicenseNumber = $"MED-%_\\{number}" });
        else
            db.Staff.Add(new StaffMember { UserId = user.Id, EmployeeNumber = employeeNumber, StaffRole = StaffRole.Receptionist });
        await db.SaveChangesAsync();
    }

    private async Task<string> LoginAsync(string identification)
    {
        using var response = await _client.PostAsJsonAsync("/api/auth/login", new LoginRequest { NationalIdentificationNumber = identification, Password = Password });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AuthenticationResponse>())!.AccessToken;
    }

    private async Task<HttpResponseMessage> GetAsync(string path, string? token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        if (token != null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await _client.SendAsync(request);
    }

    private async Task<JsonElement> ReadAsync(string path)
    {
        using var response = await GetAsync(path, _token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return json.RootElement.Clone();
    }

    [Theory]
    [InlineData("doctors", "doctorId", 2)]
    [InlineData("staff", "staffId", 3)]
    public async Task Directory_ReturnsOnlyContractFieldsIncludingLegacyRecords(string resource, string idField, int count)
    {
        var body = await ReadAsync($"/api/{resource}");
        Assert.Equal(5, body.EnumerateObject().Count());
        Assert.Equal(1, body.GetProperty("page").GetInt32());
        Assert.Equal(25, body.GetProperty("pageSize").GetInt32());
        Assert.Equal(count, body.GetProperty("totalCount").GetInt32());
        Assert.Equal(1, body.GetProperty("totalPages").GetInt32());
        var items = body.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(count, items.Count);
        Assert.Contains(items, item => item.GetProperty("nationalIdentificationNumber").ValueKind == JsonValueKind.Null);
        var expected = new[] { "userId", idField, "firstName", "lastName", "email", "nationalIdentificationNumber", "employeeNumber", resource == "doctors" ? "medicalLicenseNumber" : "staffRole", "accountStatus" }.Order().ToArray();
        foreach (var item in items)
        {
            Assert.Equal(expected, item.EnumerateObject().Select(property => property.Name).Order().ToArray());
            Assert.NotEqual(Guid.Empty, item.GetProperty(idField).GetGuid());
            Assert.Equal(JsonValueKind.String, item.GetProperty("accountStatus").ValueKind);
            if (resource == "staff")
                Assert.Contains(item.GetProperty("staffRole").GetString(), new[] { "Administrator", "Receptionist" });
        }
    }

    [Theory]
    [InlineData("doctors", "doctorId")]
    [InlineData("staff", "staffId")]
    public async Task Detail_ReturnsCurrentProfileIncludingInactiveAccountsAndLegacyIdentification(string resource, string idField)
    {
        var directory = await ReadAsync($"/api/{resource}");
        foreach (var item in directory.GetProperty("items").EnumerateArray())
        {
            var detail = await ReadAsync($"/api/{resource}/{item.GetProperty(idField).GetGuid()}");
            Assert.Equal(item.GetRawText(), detail.GetRawText());
        }

        var target = directory.GetProperty("items")[0];
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HospitalDbContext>();
            var user = await db.Users.SingleAsync(user => user.Id == target.GetProperty("userId").GetGuid());
            user.FirstName = "Updated";
            await db.SaveChangesAsync();
        }
        var updated = await ReadAsync($"/api/{resource}/{target.GetProperty(idField).GetGuid()}");
        Assert.Equal("Updated", updated.GetProperty("firstName").GetString());
    }

    [Theory]
    [InlineData("doctors", "staff", "staffId")]
    [InlineData("staff", "doctors", "doctorId")]
    public async Task Detail_RejectsMissingProfilesUserIdsAndOtherProfileIds(string resource, string otherResource, string otherIdField)
    {
        var other = (await ReadAsync($"/api/{otherResource}")).GetProperty("items")[0];
        foreach (var id in new[] { Guid.NewGuid(), Guid.Empty, _administratorId, other.GetProperty(otherIdField).GetGuid() })
        {
            using var response = await GetAsync($"/api/{resource}/{id}", _token);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            var error = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal("not_found", error.GetProperty("error").GetString());
        }
        using var malformed = await GetAsync($"/api/{resource}/not-a-guid", _token);
        Assert.Equal(HttpStatusCode.BadRequest, malformed.StatusCode);
    }

    private async Task<HttpResponseMessage> UpdateAsync(string path, Dictionary<string, object?> body, string? token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, path) { Content = JsonContent.Create(body) };
        if (token is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await _client.SendAsync(request);
    }

    private static Dictionary<string, object?> EmployeeUpdate(string resource)
    {
        var body = new Dictionary<string, object?>
        {
            ["firstName"] = "Updated", ["lastName"] = "Employee", ["email"] = " Updated@Example.com ",
            ["nationalIdentificationNumber"] = "00001234"
        };
        if (resource == "doctors")
            body["medicalLicenseNumber"] = " MED-UPDATED ";
        return body;
    }

    [Theory]
    [InlineData("doctors", "doctorId", "Suspended")]
    [InlineData("staff", "staffId", "Deactivated")]
    public async Task Update_PersistsLegacyEmployeeChangesAndPreservesAccountState(string resource, string idField, string status)
    {
        var original = (await ReadAsync($"/api/{resource}?accountStatus={status}")).GetProperty("items")[0];
        var path = $"/api/{resource}/{original.GetProperty(idField).GetGuid()}";
        var body = EmployeeUpdate(resource);
        body["nationalIdentificationNumber"] = null;
        using var legacy = await UpdateAsync(path, body, _token);
        Assert.Equal(HttpStatusCode.NoContent, legacy.StatusCode);

        body["nationalIdentificationNumber"] = "00001234";
        using var response = await UpdateAsync(path, body, _token);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        var updated = await ReadAsync(path);
        foreach (var field in new[] { "userId", idField, "employeeNumber", "accountStatus" })
            Assert.Equal(original.GetProperty(field).GetString(), updated.GetProperty(field).GetString());
        Assert.Equal("Updated", updated.GetProperty("firstName").GetString());
        Assert.Equal("Employee", updated.GetProperty("lastName").GetString());
        Assert.Equal("updated@example.com", updated.GetProperty("email").GetString());
        Assert.Equal("00001234", updated.GetProperty("nationalIdentificationNumber").GetString());
        if (resource == "doctors")
            Assert.Equal("MED-UPDATED", updated.GetProperty("medicalLicenseNumber").GetString());
        else
            Assert.Equal(original.GetProperty("staffRole").GetString(), updated.GetProperty("staffRole").GetString());

        await LoginAsync("00001234");
        body["nationalIdentificationNumber"] = null;
        using var removeIdentification = await UpdateAsync(path, body, _token);
        Assert.Equal(HttpStatusCode.BadRequest, removeIdentification.StatusCode);
    }

    [Theory]
    [InlineData("doctors", "doctorId", "email", " EMPLOYEE3@EXAMPLE.COM ")]
    [InlineData("staff", "staffId", "nationalIdentificationNumber", "01234567")]
    [InlineData("doctors", "doctorId", "medicalLicenseNumber", " MED-%_\\1 ")]
    public async Task Update_RejectsUniqueConflictsWithoutSavingAnyChanges(string resource, string idField, string field, string value)
    {
        var original = (await ReadAsync($"/api/{resource}?name=Zoe")).GetProperty("items")[0];
        var path = $"/api/{resource}/{original.GetProperty(idField).GetGuid()}";
        var body = EmployeeUpdate(resource);
        body[field] = value;

        using var response = await UpdateAsync(path, body, _token);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(original.GetRawText(), (await ReadAsync(path)).GetRawText());
    }

    [Theory]
    [InlineData("doctors", "doctorId", "accountStatus")]
    [InlineData("staff", "staffId", "staffRole")]
    public async Task Update_RequiresActiveAdministratorAndRejectsInvalidRequests(string resource, string idField, string extraField)
    {
        var original = (await ReadAsync($"/api/{resource}?name=Ana")).GetProperty("items")[0];
        var path = $"/api/{resource}/{original.GetProperty(idField).GetGuid()}";
        var body = EmployeeUpdate(resource);
        using var anonymous = await UpdateAsync(path, body, null);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        using var receptionist = await UpdateAsync(path, body, await LoginAsync("01234568"));
        Assert.Equal(HttpStatusCode.Forbidden, receptionist.StatusCode);
        using var missing = await UpdateAsync($"/api/{resource}/{Guid.NewGuid()}", body, _token);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        body[extraField] = "Administrator";
        using var unknownField = await UpdateAsync(path, body, _token);
        Assert.Equal(HttpStatusCode.BadRequest, unknownField.StatusCode);
        body.Remove(extraField);
        body["nationalIdentificationNumber"] = "";
        using var invalidIdentification = await UpdateAsync(path, body, _token);
        Assert.Equal(HttpStatusCode.BadRequest, invalidIdentification.StatusCode);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HospitalDbContext>();
            (await db.Users.SingleAsync(user => user.Id == _administratorId)).AccountStatus = AccountStatus.Suspended;
            await db.SaveChangesAsync();
        }

        using var inactive = await UpdateAsync(path, EmployeeUpdate(resource), _token);
        Assert.Equal(HttpStatusCode.Forbidden, inactive.StatusCode);
    }

    [Theory]
    [InlineData("doctors")]
    [InlineData("staff")]
    public async Task Directory_PaginatesWithStableOrderingAndSafeLargePages(string resource)
    {
        var profile = resource == "doctors" ? ProfileType.Doctor : ProfileType.Staff;
        for (var index = 10; index < 38; index++)
            await AddEmployeeAsync(profile, index, index == 10 ? "Aaron" : "Same", index < 12 ? "Adams" : "Same", null);
        var all = await ReadAsync($"/api/{resource}?pageSize=100");
        var idField = resource == "doctors" ? "doctorId" : "staffId";
        var items = all.GetProperty("items").EnumerateArray().ToArray();
        var expected = items.OrderBy(item => item.GetProperty("lastName").GetString(), StringComparer.Ordinal)
            .ThenBy(item => item.GetProperty("firstName").GetString(), StringComparer.Ordinal)
            .ThenBy(item => item.GetProperty(idField).GetGuid()).Select(item => item.GetProperty(idField).GetGuid()).ToArray();
        var first = await ReadAsync($"/api/{resource}");
        var second = await ReadAsync($"/api/{resource}?page=2");
        Assert.Equal(25, first.GetProperty("items").GetArrayLength());
        Assert.Equal(2, first.GetProperty("totalPages").GetInt32());
        Assert.Equal(expected, first.GetProperty("items").EnumerateArray().Concat(second.GetProperty("items").EnumerateArray()).Select(item => item.GetProperty(idField).GetGuid()).ToArray());
        var repeated = await ReadAsync($"/api/{resource}?page=2");
        Assert.Equal(second.GetRawText(), repeated.GetRawText());
        var beyond = await ReadAsync($"/api/{resource}?page=2147483647&pageSize=100");
        Assert.Equal(0, beyond.GetProperty("items").GetArrayLength());
        Assert.Equal(items.Length, beyond.GetProperty("totalCount").GetInt32());
    }

    [Theory]
    [InlineData("name", " aNA pER ", 1)]
    [InlineData("name", "PEREZ", 1)]
    [InlineData("name", "ana", 1)]
    [InlineData("email", " EMPLOYEE ", 2)]
    [InlineData("employeeNumber", " emp-00010 ", 2)]
    [InlineData("name", "%", 0)]
    [InlineData("name", "_", 0)]
    [InlineData("email", "%", 0)]
    [InlineData("employeeNumber", "_", 0)]
    [InlineData("name", "\\", 0)]
    public async Task Directory_SearchesLiteralPartialText(string field, string value, int expectedCount)
    {
        foreach (var resource in new[] { "doctors", "staff" })
        {
            var body = await ReadAsync($"/api/{resource}?{field}={Uri.EscapeDataString(value)}");
            Assert.Equal(expectedCount, body.GetProperty("totalCount").GetInt32());
        }
    }

    [Theory]
    [InlineData("doctors", "nationalIdentificationNumber=01234567", 1)]
    [InlineData("staff", "nationalIdentificationNumber=01234568", 1)]
    [InlineData("doctors", "nationalIdentificationNumber=11234567", 0)]
    [InlineData("doctors", "medicalLicenseNumber=med-%25_%5C1", 1)]
    [InlineData("doctors", "medicalLicenseNumber=%25", 2)]
    [InlineData("doctors", "accountStatus=Suspended", 1)]
    [InlineData("staff", "accountStatus=Deactivated", 1)]
    [InlineData("staff", "staffRole=Receptionist", 2)]
    [InlineData("staff", "staffRole=Administrator", 1)]
    [InlineData("doctors", "name=ana&email=EMPLOYEE1&nationalIdentificationNumber=01234567&employeeNumber=101&medicalLicenseNumber=1&accountStatus=Active", 1)]
    [InlineData("staff", "name=ana&email=EMPLOYEE3&nationalIdentificationNumber=01234568&employeeNumber=103&staffRole=Receptionist&accountStatus=Active", 1)]
    [InlineData("staff", "name=Ana&staffRole=Administrator", 0)]
    public async Task Directory_FiltersBeforeCountingAndPagination(string resource, string query, int count)
    {
        var body = await ReadAsync($"/api/{resource}?{query}&pageSize=1");
        Assert.Equal(count, body.GetProperty("totalCount").GetInt32());
        Assert.Equal(count, body.GetProperty("totalPages").GetInt32());
        Assert.Equal(Math.Min(count, 1), body.GetProperty("items").GetArrayLength());
        if (query.StartsWith("nationalIdentificationNumber=0"))
            Assert.Equal(query.Split('=')[1], body.GetProperty("items")[0].GetProperty("nationalIdentificationNumber").GetString());
        var beyond = await ReadAsync($"/api/{resource}?{query}&page=5");
        Assert.Equal(0, beyond.GetProperty("items").GetArrayLength());
        Assert.Equal(count, beyond.GetProperty("totalCount").GetInt32());
    }

    [Theory]
    [InlineData("doctors")]
    [InlineData("staff")]
    public async Task Directory_IgnoresEmptyAndWhitespaceFilters(string resource)
    {
        var original = await ReadAsync($"/api/{resource}");
        var filtered = await ReadAsync($"/api/{resource}?name=%20%20&email=&nationalIdentificationNumber=%20&employeeNumber=%20&accountStatus=%20&medicalLicenseNumber=%20&staffRole=%20");
        Assert.Equal(original.GetRawText(), filtered.GetRawText());
    }

    [Theory]
    [InlineData("page", "0")]
    [InlineData("page", "-1")]
    [InlineData("page", "2147483648")]
    [InlineData("page", "1.5")]
    [InlineData("page", "abc")]
    [InlineData("page", "")]
    [InlineData("pageSize", "0")]
    [InlineData("pageSize", "-1")]
    [InlineData("pageSize", "101")]
    [InlineData("pageSize", "2147483648")]
    [InlineData("pageSize", "abc")]
    [InlineData("pageSize", "")]
    [InlineData("accountStatus", "2")]
    [InlineData("accountStatus", "active")]
    [InlineData("accountStatus", "Unknown")]
    [InlineData("nationalIdentificationNumber", "0123456")]
    [InlineData("nationalIdentificationNumber", "012345678")]
    [InlineData("nationalIdentificationNumber", " 01234567")]
    [InlineData("nationalIdentificationNumber", "01234567 ")]
    [InlineData("nationalIdentificationNumber", "0.123.456-7")]
    [InlineData("nationalIdentificationNumber", "０１２３４５６７")]
    [InlineData("nationalIdentificationNumber", "0123456a")]
    public async Task Directory_ReturnsFieldSpecificValidationErrors(string field, string value)
    {
        foreach (var resource in new[] { "doctors", "staff" })
        {
            using var response = await GetAsync($"/api/{resource}?{field}={Uri.EscapeDataString(value)}", _token);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.Contains(body.RootElement.GetProperty("errors").EnumerateObject(), error => error.Name.Equals(field, StringComparison.OrdinalIgnoreCase));
        }
    }

    [Theory]
    [InlineData("1")]
    [InlineData("Staff")]
    [InlineData("administrator")]
    public async Task StaffDirectory_RejectsUnsupportedRoles(string role)
    {
        using var response = await GetAsync($"/api/staff?staffRole={role}", _token);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(body.RootElement.GetProperty("errors").TryGetProperty("StaffRole", out _));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("invalid-token")]
    public async Task Directory_RejectsMissingOrInvalidAuthentication(string? token)
    {
        foreach (var resource in new[] { "doctors", "staff" })
        {
            foreach (var path in new[] { $"/api/{resource}", $"/api/{resource}/{Guid.NewGuid()}" })
            {
                using var response = await GetAsync(path, token);
                Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            }
        }
    }

    [Theory]
    [InlineData("expiredToken")]
    [InlineData("expiredSession")]
    [InlineData("revoked")]
    public async Task Directory_RejectsExpiredAndRevokedAuthentication(string failure)
    {
        if (failure == "expiredToken")
        {
            using var scope = _factory.Services.CreateScope();
            var settings = scope.ServiceProvider.GetRequiredService<IOptions<JwtSettings>>().Value;
            var original = new JwtSecurityTokenHandler().ReadJwtToken(_token);
            var expired = new JwtSecurityToken(settings.Issuer, settings.Audience, original.Claims,
                DateTime.UtcNow.AddMinutes(-20), DateTime.UtcNow.AddMinutes(-1),
                new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(settings.SigningKey)), SecurityAlgorithms.HmacSha256));
            _token = new JwtSecurityTokenHandler().WriteToken(expired);
        }
        else
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<HospitalDbContext>();
            var session = await db.AuthenticationSessions.SingleAsync();
            if (failure == "revoked") session.RevokedAt = DateTimeOffset.UtcNow;
            else
            {
                session.CreatedAt = DateTimeOffset.UtcNow.AddDays(-8);
                session.ExpiresAt = session.CreatedAt.AddDays(7);
            }
            await db.SaveChangesAsync();
        }
        foreach (var resource in new[] { "doctors", "staff" })
        {
            foreach (var path in new[] { $"/api/{resource}", $"/api/{resource}/{Guid.NewGuid()}" })
            {
                using var response = await GetAsync(path, _token);
                Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            }
        }
    }

    [Theory]
    [InlineData("role")]
    [InlineData("PendingVerification")]
    [InlineData("Suspended")]
    [InlineData("Deactivated")]
    public async Task Directory_RechecksCurrentAdministratorPermissions(string change)
    {
        await ReadAsync("/api/doctors");
        await ReadAsync("/api/staff");
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<HospitalDbContext>();
            if (change == "role")
                (await db.Staff.SingleAsync(staff => staff.UserId == _administratorId)).StaffRole = StaffRole.Receptionist;
            else
                (await db.Users.SingleAsync(user => user.Id == _administratorId)).AccountStatus = Enum.Parse<AccountStatus>(change);
            await db.SaveChangesAsync();
        }
        foreach (var resource in new[] { "doctors", "staff" })
        {
            foreach (var path in new[] { $"/api/{resource}", $"/api/{resource}/{Guid.NewGuid()}" })
            {
                using var response = await GetAsync(path, _token);
                Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            }
        }
    }

    [Theory]
    [InlineData("Patient")]
    [InlineData("Doctor")]
    [InlineData("Receptionist")]
    public async Task Directory_RejectsOtherProfilesEvenWithStaleAdministratorClaim(string role)
    {
        if (role == "Patient")
        {
            using var registration = await _client.PostAsJsonAsync("/api/patients/register", new RegisterPatientRequest
            {
                FirstName = "Test", LastName = "Patient", Email = "patient@example.com", Password = Password,
                NationalIdentificationNumber = "11111111", PhoneNumber = "099123456", DateOfBirth = new DateOnly(2000, 1, 1)
            });
            Assert.Equal(HttpStatusCode.Created, registration.StatusCode);
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<HospitalDbContext>();
            (await db.Users.SingleAsync(user => user.NationalIdentificationNumber == "11111111")).AccountStatus = AccountStatus.Active;
            await db.SaveChangesAsync();
        }
        var token = await LoginAsync(role switch { "Patient" => "11111111", "Doctor" => "01234567", _ => "01234568" });
        using (var scope = _factory.Services.CreateScope())
        {
            var settings = scope.ServiceProvider.GetRequiredService<IOptions<JwtSettings>>().Value;
            var original = new JwtSecurityTokenHandler().ReadJwtToken(token);
            var stale = new JwtSecurityToken(settings.Issuer, settings.Audience,
                original.Claims.Append(new Claim(ClaimTypes.Role, "Administrator")), DateTime.UtcNow.AddSeconds(-1), DateTime.UtcNow.AddMinutes(10),
                new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(settings.SigningKey)), SecurityAlgorithms.HmacSha256));
            token = new JwtSecurityTokenHandler().WriteToken(stale);
        }
        foreach (var resource in new[] { "doctors", "staff" })
        {
            foreach (var path in new[] { $"/api/{resource}", $"/api/{resource}/{Guid.NewGuid()}" })
            {
                using var response = await GetAsync(path, token);
                Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
            }
        }
    }
}
