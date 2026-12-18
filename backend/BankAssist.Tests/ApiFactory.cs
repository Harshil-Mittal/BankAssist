using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using BankAssist.Api.Controllers;
using BankAssist.Application.Applications;
using BankAssist.Application.Auth;
using BankAssist.Application.Kyc;
using BankAssist.Application.Products;
using BankAssist.Application.Profile;
using BankAssist.Domain.Enums;
using BankAssist.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using Npgsql;

namespace BankAssist.Tests;

/// <summary>
/// Runs the real API in memory: routing, authentication, policies, validation and error handling are all the real ones.
/// Uses EF InMemory by default. Set BANKASSIST_TEST_DB to a PostgreSQL connection string to run the same tests on PostgreSQL.
/// </summary>
public class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string Password = "Str0ng!Passw0rd";
    public static readonly string? PostgresServer = Environment.GetEnvironmentVariable("BANKASSIST_TEST_DB");
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    private readonly string _database = $"bankassist_test_{Guid.NewGuid():N}";
    private readonly string _files = Path.Combine(Path.GetTempPath(), $"bankassist-{Guid.NewGuid():N}");

    public FakeTimeProvider Time { get; init; } = new(DateTimeOffset.UtcNow);
    protected virtual int LoginsPerMinute => 10_000;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Default", ConnectionString ?? "unused");
        builder.UseSetting("Jwt:Key", "a-test-only-signing-key-of-enough-length");
        builder.UseSetting("Seed:DemoPassword", Password);
        builder.UseSetting("Storage:LocalPath", Path.Combine(_files, "files"));
        builder.UseSetting("Email:LocalPath", Path.Combine(_files, "emails"));
        builder.UseSetting("Serilog:MinimumLevel:Default", "Fatal");
        builder.UseSetting("RateLimiting:LoginPerMinute", LoginsPerMinute.ToString());
        builder.UseSetting("RateLimiting:SessionPerMinute", "10000");
        builder.UseSetting("RateLimiting:AiPerMinute", "10000");
        builder.ConfigureServices(services =>
        {
            services.Replace(ServiceDescriptor.Singleton<TimeProvider>(Time));
            if (PostgresServer is not null) return;
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();
            services.AddDbContext<AppDbContext>(options => options.UseInMemoryDatabase(_database)
                .ConfigureWarnings(warnings => warnings.Ignore(InMemoryEventId.TransactionIgnoredWarning)));
        });
    }

    private string? ConnectionString => PostgresServer is null ? null
        : new NpgsqlConnectionStringBuilder(PostgresServer) { Database = _database, Pooling = false }.ConnectionString;

    public async Task InitializeAsync()
    {
        await using var scope = Services.CreateAsyncScope();
        if (PostgresServer is not null) await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.MigrateAsync();
        await scope.ServiceProvider.GetRequiredService<DataSeeder>().SeedAsync();
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        if (PostgresServer is not null)
        {
            await using var scope = Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.EnsureDeletedAsync();
        }
        await base.DisposeAsync();
        if (Directory.Exists(_files)) Directory.Delete(_files, recursive: true);
    }

    /// <summary>HTTPS, because the refresh cookie is marked Secure outside development.</summary>
    public HttpClient Anonymous() => CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    public Task<HttpClient> AgentAsync() => LoginAsync(DataSeeder.AgentEmail);
    public Task<HttpClient> AdminAsync() => LoginAsync(DataSeeder.AdminEmail);

    public async Task<HttpClient> LoginAsync(string email)
    {
        var client = Anonymous();
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, Password));
        return Authorize(client, (await response.ReadAsync<LoginResponse>()).Session!);
    }

    /// <summary>A new customer, so that tests sharing this factory do not affect one another.</summary>
    public async Task<HttpClient> CustomerAsync(bool withProfile = true, string name = "Ravi Kumar")
    {
        var client = Anonymous();
        var response = await client.PostAsJsonAsync("/api/v1/auth/register", new RegisterRequest(name, $"{Guid.NewGuid():N}@example.com", Password));
        Authorize(client, await response.ReadAsync<AuthResponse>());
        if (withProfile)
        {
            var profile = new UpdateProfileRequest(name, new DateOnly(1990, 1, 31), "9812345678", "4 Park Street", "Kolkata", "West Bengal", "700016", "ABCPK4321L");
            (await client.PutAsJsonAsync("/api/v1/profile/me", profile)).EnsureSuccessStatusCode();
        }
        return client;
    }

    public async Task InDbAsync(Func<AppDbContext, Task> action)
    {
        await using var scope = Services.CreateAsyncScope();
        await action(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    private static HttpClient Authorize(HttpClient client, AuthResponse session)
    {
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
        return client;
    }
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFactory>
{
    public const string Name = "Api";
}

internal static class ApiExtensions
{
    public static readonly byte[] Pdf = [.. "%PDF-1.7\n"u8, .. new byte[200]];

    public static async Task<T> ReadAsync<T>(this HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        response.IsSuccessStatusCode.Should().BeTrue("the response was {0}: {1}", response.StatusCode, body);
        return JsonSerializer.Deserialize<T>(body, ApiFactory.Json)!;
    }

    public static async Task<T> GetAsync<T>(this HttpClient client, string url) => await (await client.GetAsync(url)).ReadAsync<T>();

    public static Task<HttpResponseMessage> SendJsonAsync(this HttpClient client, string url, object body) =>
        client.PostAsJsonAsync(url, body, ApiFactory.Json);

    public static async Task<T> PostAsync<T>(this HttpClient client, string url, object body) =>
        await (await client.SendJsonAsync(url, body)).ReadAsync<T>();

    public static async Task<CreateApplicationRequest> ApplicationRequestAsync(this HttpClient client, ProductType type = ProductType.PersonalLoan)
    {
        var product = (await client.GetAsync<List<ProductDto>>("/api/v1/products")).First(p => p.Type == type);
        return new CreateApplicationRequest(product.Id, product.MinAmount, type == ProductType.PersonalLoan ? 24 : null, 900_000, EmploymentType.Salaried, null);
    }

    public static async Task<ApplicationDetailDto> ApplyAsync(this HttpClient client, ProductType type = ProductType.PersonalLoan) =>
        await client.PostAsync<ApplicationDetailDto>("/api/v1/applications", await client.ApplicationRequestAsync(type));

    public static Task<HttpResponseMessage> UploadAsync(
        this HttpClient client, Guid applicationId, KycDocumentType type, byte[]? content = null, string fileName = "document.pdf") =>
        client.PostAsync($"/api/v1/applications/{applicationId}/documents", new MultipartFormDataContent
        {
            { new StringContent(type.ToString()), "type" },
            { new ByteArrayContent(content ?? Pdf), "file", fileName }
        });

    public static Task<HttpResponseMessage> MoveAsync(this HttpClient agent, Guid applicationId, ApplicationStatus status, string? remarks = null) =>
        agent.SendJsonAsync($"/api/v1/applications/{applicationId}/status", new ChangeStatusRequest(status, remarks));

    public static async Task UploadAndVerifyAllAsync(this HttpClient agent, HttpClient customer, Guid applicationId)
    {
        foreach (var type in Enum.GetValues<KycDocumentType>())
        {
            var document = await (await customer.UploadAsync(applicationId, type)).ReadAsync<KycDocumentDto>();
            (await agent.SendJsonAsync($"/api/v1/applications/{applicationId}/documents/{document.Id}/review", new ReviewDocumentRequest(true, null)))
                .EnsureSuccessStatusCode();
        }
    }
}
