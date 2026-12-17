using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using HospitalPlatform.Api.Features.Authentication.DTOs;
using HospitalPlatform.Api.Features.Doctors.DTOs;
using HospitalPlatform.Api.Features.MedicalSpecialties.DTOs;
using HospitalPlatform.Api.Features.Users.Models;
using HospitalPlatform.Api.Infrastructure.Persistence;
using HospitalPlatform.Api.Infrastructure.Persistence.Seeds;
using HospitalPlatform.Api.Tests.Shared.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace HospitalPlatform.Api.Tests.Integration.Features.MedicalSpecialties;

public class MedicalSpecialtyTests
{
    [Fact]
    public async Task Catalog_AdminCanManageSpecialtiesAndDoctorAssignments()
    {
        await using var factory = new HospitalApiFactory();
        await factory.InitializeAsync();
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        const string path = "/api/medical-specialties";
        const string identification = "90000001";
        const string password = "Ab1!_?xy";
        using (var scope = factory.Services.CreateScope())
        {
            await DatabaseSeed.SeedAsync(scope.ServiceProvider.GetRequiredService<HospitalDbContext>(),
                scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>(), password, identification);
        }

        var request = new MedicalSpecialtyRequest(" Cardiology ", true);
        using var unauthorized = await client.PostAsJsonAsync(path, request);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);

        using var login = await client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest { NationalIdentificationNumber = identification, Password = password });
        login.EnsureSuccessStatusCode();
        var tokens = await login.Content.ReadFromJsonAsync<AuthenticationResponse>();
        Assert.NotNull(tokens);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);

        using var invalid = await client.PostAsJsonAsync(path, new MedicalSpecialtyRequest(" ", true));
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using var created = await client.PostAsJsonAsync(path, request);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var specialty = await created.Content.ReadFromJsonAsync<MedicalSpecialtyResponse>();
        Assert.NotNull(specialty);
        Assert.Equal("Cardiology", specialty.Name);

        using var publicClient = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        var active = await publicClient.GetFromJsonAsync<List<MedicalSpecialtyResponse>>(path);
        Assert.Equal(specialty, Assert.Single(active!));

        using var updated = await client.PutAsJsonAsync($"{path}/{specialty.Id}", request with { IsActive = false });
        Assert.Equal(HttpStatusCode.NoContent, updated.StatusCode);
        Assert.Empty((await publicClient.GetFromJsonAsync<List<MedicalSpecialtyResponse>>(path))!);
        var all = await client.GetFromJsonAsync<List<MedicalSpecialtyResponse>>($"{path}/all");
        Assert.Equal(specialty with { IsActive = false }, Assert.Single(all!));

        using var registration = await client.PostAsJsonAsync("/api/doctors/register", new RegisterDoctorRequest
        {
            FirstName = "Ana", LastName = "Perez", Email = "doctor@example.test",
            NationalIdentificationNumber = "90000002", Password = password, MedicalLicenseNumber = "MED-100"
        });
        Assert.Equal(HttpStatusCode.Created, registration.StatusCode);
        var doctor = await registration.Content.ReadFromJsonAsync<RegisterDoctorResponse>();
        Assert.NotNull(doctor);
        var assignments = $"/api/doctors/{doctor.DoctorId}/specialties";
        var assignment = $"{assignments}/{specialty.Id}";

        var writes = await Task.WhenAll(client.PutAsync(assignment, null), client.PutAsync(assignment, null));
        foreach (var write in writes)
        {
            using (write)
                Assert.Equal(HttpStatusCode.NoContent, write.StatusCode);
        }

        var assigned = await client.GetFromJsonAsync<List<MedicalSpecialtyResponse>>(assignments);
        Assert.Equal(specialty with { IsActive = false }, Assert.Single(assigned!));

        using var doctorLogin = await publicClient.PostAsJsonAsync("/api/auth/login",
            new LoginRequest { NationalIdentificationNumber = "90000002", Password = password });
        doctorLogin.EnsureSuccessStatusCode();
        var doctorTokens = await doctorLogin.Content.ReadFromJsonAsync<AuthenticationResponse>();
        Assert.NotNull(doctorTokens);
        publicClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", doctorTokens.AccessToken);
        using var forbidden = await publicClient.DeleteAsync(assignment);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        using var removed = await client.DeleteAsync(assignment);
        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        Assert.Empty((await client.GetFromJsonAsync<List<MedicalSpecialtyResponse>>(assignments))!);
    }
}
