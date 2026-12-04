using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace HospitalPlatform.Api.Tests.Integration.Infrastructure;

public class OpenApiTests
{
    [Theory]
    [InlineData("Development", HttpStatusCode.OK)]
    [InlineData("Production", HttpStatusCode.NotFound)]
    [InlineData("Testing", HttpStatusCode.NotFound)]
    public async Task Documentation_IsAvailableOnlyInDevelopment(string environment, HttpStatusCode expectedStatus)
    {
        await using var factory = CreateFactory(environment);
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        using var ui = await client.GetAsync("/swagger/index.html");
        using var document = await client.GetAsync("/openapi/v1.json");
        using var script = await client.GetAsync("/swagger/swagger-ui-bundle.js");
        using var initializer = await client.GetAsync("/swagger/index.js");
        Assert.Equal(expectedStatus, ui.StatusCode);
        Assert.Equal(expectedStatus, document.StatusCode);
        Assert.Equal(expectedStatus, script.StatusCode);
        Assert.Equal(expectedStatus, initializer.StatusCode);
        if (environment == "Development")
        {
            Assert.Contains("id=\"swagger-ui\"", await ui.Content.ReadAsStringAsync());
            Assert.Contains("/openapi/v1.json", await initializer.Content.ReadAsStringAsync());
        }
    }

    [Fact]
    public async Task OpenApi_DescribesJwtSecurityOnlyForProtectedOperations()
    {
        await using var factory = CreateFactory("Development");
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        using var response = await client.GetAsync("/openapi/v1.json");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var bearer = json.RootElement.GetProperty("components").GetProperty("securitySchemes").GetProperty("Bearer");
        Assert.Equal("http", bearer.GetProperty("type").GetString());
        Assert.Equal("bearer", bearer.GetProperty("scheme").GetString());
        Assert.Equal("JWT", bearer.GetProperty("bearerFormat").GetString());
        var paths = json.RootElement.GetProperty("paths");
        foreach (var (path, method) in new[]
        {
            ("/api/auth/session", "get"), ("/api/auth/logout", "post"),
            ("/api/doctors", "get"), ("/api/staff", "get"),
            ("/api/doctors/{doctorId}", "get"), ("/api/staff/{staffId}", "get"),
            ("/api/doctors/{doctorId}", "put"), ("/api/staff/{staffId}", "put"),
            ("/api/users/me", "get"), ("/api/patients/me", "get"), ("/api/staff/register", "post"),
            ("/api/doctors/register", "post")
        })
        {
            var security = paths.GetProperty(path).GetProperty(method).GetProperty("security");
            Assert.Contains(security.EnumerateArray(), requirement => requirement.TryGetProperty("Bearer", out _));
        }
        foreach (var path in new[] { "/api/auth/login", "/api/auth/refresh", "/api/patients/register" })
        {
            var operation = paths.GetProperty(path).GetProperty("post");
            Assert.False(operation.TryGetProperty("security", out var security) && security.GetArrayLength() > 0);
        }
        Assert.True(paths.GetProperty("/api/staff/register").GetProperty("post").GetProperty("responses").TryGetProperty("201", out _));
        Assert.True(paths.GetProperty("/api/doctors/register").GetProperty("post").GetProperty("responses").TryGetProperty("201", out _));
        Assert.False(json.RootElement.TryGetProperty("security", out var globalSecurity) && globalSecurity.GetArrayLength() > 0);
    }

    [Theory]
    [InlineData("/api/doctors", "doctorId", "medicalLicenseNumber")]
    [InlineData("/api/staff", "staffId", "staffRole")]
    public async Task OpenApi_DescribesDirectoryQueriesAndSafeResponseSchemas(string path, string idField, string specificField)
    {
        await using var factory = CreateFactory("Development");
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        using var response = await client.GetAsync("/openapi/v1.json");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var operation = json.RootElement.GetProperty("paths").GetProperty(path).GetProperty("get");
        var names = operation.GetProperty("parameters").EnumerateArray().Select(parameter => parameter.GetProperty("name").GetString()).ToArray();
        foreach (var name in new[] { "page", "pageSize", "name", "email", "nationalIdentificationNumber", "employeeNumber", "accountStatus", specificField })
            Assert.Contains(names, value => string.Equals(value, name, StringComparison.OrdinalIgnoreCase));
        foreach (var status in new[] { "200", "400", "401", "403" })
            Assert.True(operation.GetProperty("responses").TryGetProperty(status, out _));
        var schemas = json.RootElement.GetProperty("components").GetProperty("schemas");
        var envelopeReference = operation.GetProperty("responses").GetProperty("200").GetProperty("content").GetProperty("application/json").GetProperty("schema").GetProperty("$ref").GetString()!;
        var envelope = schemas.GetProperty(envelopeReference.Split('/').Last()).GetProperty("properties");
        Assert.Equal(new[] { "items", "page", "pageSize", "totalCount", "totalPages" }.Order(), envelope.EnumerateObject().Select(property => property.Name).Order());
        var itemReference = envelope.GetProperty("items").GetProperty("items").GetProperty("$ref").GetString()!;
        var item = schemas.GetProperty(itemReference.Split('/').Last()).GetProperty("properties");
        Assert.Equal(new[] { "userId", idField, "firstName", "lastName", "email", "nationalIdentificationNumber", "employeeNumber", specificField, "accountStatus" }.Order(), item.EnumerateObject().Select(property => property.Name).Order());
        Assert.Equal("string", item.GetProperty("accountStatus").GetProperty("type").GetString());
    }

    [Theory]
    [InlineData("/api/doctors/{doctorId}", "doctorId", "DoctorDirectoryItem")]
    [InlineData("/api/staff/{staffId}", "staffId", "StaffDirectoryItem")]
    public async Task OpenApi_DescribesDetailIdentifiersAndResponses(string path, string idField, string schemaName)
    {
        await using var factory = CreateFactory("Development");
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        using var response = await client.GetAsync("/openapi/v1.json");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var operation = json.RootElement.GetProperty("paths").GetProperty(path).GetProperty("get");
        var parameter = Assert.Single(operation.GetProperty("parameters").EnumerateArray());
        Assert.Equal(idField, parameter.GetProperty("name").GetString());
        Assert.Equal("path", parameter.GetProperty("in").GetString());
        Assert.True(parameter.GetProperty("required").GetBoolean());
        Assert.Equal("uuid", parameter.GetProperty("schema").GetProperty("format").GetString());
        foreach (var status in new[] { "200", "400", "401", "403", "404" })
            Assert.True(operation.GetProperty("responses").TryGetProperty(status, out _));
        var reference = operation.GetProperty("responses").GetProperty("200").GetProperty("content")
            .GetProperty("application/json").GetProperty("schema").GetProperty("$ref").GetString();
        Assert.Equal($"#/components/schemas/{schemaName}", reference);
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Testing")]
    public void TestSeed_OutsideDevelopment_IsRejectedBeforeDatabaseAccess(string environment)
    {
        using var factory = CreateFactory(environment).WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?> { ["seed"] = "true", ["seed-test-data"] = "true" })));
        var exception = Assert.Throws<InvalidOperationException>(() => factory.CreateClient());
        Assert.Equal("Test data can only be seeded in Development.", exception.Message);
    }

    private static WebApplicationFactory<Program> CreateFactory(string environment)
    {
        return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(environment);
            builder.ConfigureLogging(logging => logging.ClearProviders());
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ConnectionStrings:HospitalDatabase"] = "Host=127.0.0.1;Port=1;Database=hospital_swagger_test;Username=unused;Password=unused;Timeout=1",
                    ["Authentication:SigningKey"] = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)),
                    ["seed"] = "false"
                }));
        });
    }
}
