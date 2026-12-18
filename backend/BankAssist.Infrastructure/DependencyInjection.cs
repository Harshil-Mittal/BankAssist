using Amazon;
using Amazon.BedrockRuntime;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.SimpleEmailV2;
using BankAssist.Application.Abstractions;
using BankAssist.Application.Assistant;
using BankAssist.Application.Auth;
using BankAssist.Application.Common;
using BankAssist.Application.Settings;
using BankAssist.Application.Users;
using BankAssist.Domain.Enums;
using BankAssist.Infrastructure.Assistant;
using BankAssist.Infrastructure.Email;
using BankAssist.Infrastructure.Identity;
using BankAssist.Infrastructure.Persistence;
using BankAssist.Infrastructure.Storage;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Npgsql;

namespace BankAssist.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration) => services
        .AddPersistence()
        .AddIdentityAndTokens(configuration)
        .AddFileStorage(configuration)
        .AddEmail(configuration)
        .AddAssistant(configuration);

    private static IServiceCollection AddPersistence(this IServiceCollection services)
    {
        services.AddDbContext<AppDbContext>((provider, options) => options.UseNpgsql(
            ConnectionString(provider.GetRequiredService<IConfiguration>()),
            // One query per included collection, instead of one join that multiplies rows.
            npgsql => npgsql.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery)));
        services.AddScoped<IAppDbContext>(provider => provider.GetRequiredService<AppDbContext>());
        services.AddScoped<DataSeeder>();
        return services;
    }

    /// <summary>In AWS the address is an ordinary setting and only the password is a secret, so the two are joined here.</summary>
    private static string ConnectionString(IConfiguration configuration)
    {
        var connection = configuration.GetConnectionString("Default")
            ?? throw new InvalidOperationException("ConnectionStrings:Default is not set. Run scripts/setup-local.sh first.");
        return configuration["DbPassword"] is { Length: > 0 } password
            ? new NpgsqlConnectionStringBuilder(connection) { Password = password }.ConnectionString
            : connection;
    }

    private static IServiceCollection AddIdentityAndTokens(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<JwtOptions>().Bind(configuration.GetSection(JwtOptions.Section)).ValidateDataAnnotations().ValidateOnStart();

        services.AddIdentityCore<AppUser>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.Password.RequiredLength = 10;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<AppDbContext>()
            .AddDefaultTokenProviders();

        // Password reset links work once (the password change invalidates them) and for one hour.
        services.Configure<DataProtectionTokenProviderOptions>(options => options.TokenLifespan = TimeSpan.FromHours(1));
        services.AddDataProtection().SetApplicationName("BankAssist").PersistKeysToDbContext<AppDbContext>();
        services.AddOptions<AppOptions>().Bind(configuration.GetSection(AppOptions.Section));

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwt) =>
            {
                bearer.MapInboundClaims = false;
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Value.Issuer,
                    ValidAudience = jwt.Value.Audience,
                    IssuerSigningKey = jwt.Value.SigningKey,
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    NameClaimType = AppClaims.Name,
                    RoleClaimType = AppClaims.Role,
                    ClockSkew = TimeSpan.FromSeconds(30)
                };
            });

        services.AddSingleton<TokenFactory>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUserAdminService, UserAdminService>();
        services.AddScoped<IUserDirectory, UserDirectory>();
        return services;
    }

    private static IServiceCollection AddFileStorage(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(StorageOptions.Section);
        services.Configure<StorageOptions>(section);
        switch (section.Get<StorageOptions>()?.Provider ?? "Local")
        {
            case "S3":
                services.AddSingleton<IAmazonS3>(_ => new AmazonS3Client());
                services.AddSingleton<IFileStorage, S3FileStorage>();
                break;
            case "Local":
                services.AddDataProtection();
                services.AddSingleton<LocalFileStorage>();
                services.AddSingleton<IFileStorage>(provider => provider.GetRequiredService<LocalFileStorage>());
                break;
            case var other: throw UnknownProvider(StorageOptions.Section, other);
        }
        return services;
    }

    private static IServiceCollection AddEmail(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(EmailOptions.Section);
        services.Configure<EmailOptions>(section);
        switch (section.Get<EmailOptions>()?.Provider ?? "Local")
        {
            case "Ses":
                services.AddSingleton<IAmazonSimpleEmailServiceV2>(_ => new AmazonSimpleEmailServiceV2Client());
                services.AddSingleton<IEmailSender, SesEmailSender>();
                break;
            case "Local":
                services.AddSingleton<IEmailSender, LocalEmailSender>();
                break;
            case var other: throw UnknownProvider(EmailOptions.Section, other);
        }
        services.AddScoped<OutboxDispatcher>();
        services.AddHostedService<OutboxWorker>();
        return services;
    }

    /// <summary>
    /// Every provider is registered, keyed by name, so an administrator can switch between them while the app
    /// runs. The AI features themselves go through <see cref="AiRouter"/>, which picks the chosen one.
    /// </summary>
    private static IServiceCollection AddAssistant(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(AiOptions.Section);
        services.Configure<AiOptions>(section);
        var options = section.Get<AiOptions>() ?? new AiOptions();
        if (AiProviderCatalog.Parse(options.Provider) is null) throw UnknownProvider(AiOptions.Section, options.Provider);

        services.AddKeyedSingleton<IAiAssistantService, FakeAiAssistantService>(AiProvider.Sample)
            .AddKeyedSingleton<IAiHelpChat, FakeHelpChat>(AiProvider.Sample)
            .AddKeyedSingleton<IAiApplicationReviewer, FakeApplicationReviewer>(AiProvider.Sample);

        // Built on first use, so a server that never uses Bedrock never creates the client.
        services.AddSingleton<IAmazonBedrockRuntime>(_ =>
        {
            // CloudFront gives up after 60 seconds, so there is no point in waiting longer here.
            var config = new AmazonBedrockRuntimeConfig { Timeout = TimeSpan.FromSeconds(50), MaxErrorRetry = 1 };
            if (!string.IsNullOrEmpty(options.Region)) config.RegionEndpoint = RegionEndpoint.GetBySystemName(options.Region);
            return new AmazonBedrockRuntimeClient(config);
        });
        services.AddKeyedSingleton<IModelClient>(AiProvider.Bedrock, (provider, _) =>
        {
            IAmazonBedrockRuntime bedrock;
            try
            {
                bedrock = provider.GetRequiredService<IAmazonBedrockRuntime>();
            }
            catch (AmazonClientException ex)
            {
                // For example no AWS region, which only happens outside AWS. The caller falls back or reports it.
                throw new ExternalServiceException("Amazon Bedrock is not set up on this server.", ex);
            }
            return new BedrockConverse(bedrock, options, provider.GetRequiredService<ILogger<BedrockConverse>>());
        });

        services.AddHttpClient(GroqClient.HttpClientName, client =>
        {
            client.BaseAddress = new Uri(options.Groq.BaseUrl);
            client.Timeout = TimeSpan.FromSeconds(50);
        });
        services.AddKeyedSingleton<IModelClient>(AiProvider.Groq, (provider, _) => new GroqClient(
            provider.GetRequiredService<IHttpClientFactory>().CreateClient(GroqClient.HttpClientName), options.Groq,
            provider.GetRequiredService<ILogger<GroqClient>>()));

        foreach (var model in new[] { AiProvider.Bedrock, AiProvider.Groq })
        {
            services.AddKeyedSingleton<IAiAssistantService>(model, (provider, key) => new ModelTicketAssistant(provider.GetRequiredKeyedService<IModelClient>(key)))
                .AddKeyedSingleton<IAiHelpChat>(model, (provider, key) => new ModelHelpChat(provider.GetRequiredKeyedService<IModelClient>(key)))
                .AddKeyedSingleton<IAiApplicationReviewer>(model, (provider, key) => new ModelApplicationReviewer(provider.GetRequiredKeyedService<IModelClient>(key)));
        }

        services.AddSingleton<IAiProviderCatalog, AiProviderCatalog>()
            .AddScoped<AiRouter>()
            .AddScoped<IAiAssistantService>(provider => provider.GetRequiredService<AiRouter>())
            .AddScoped<IAiHelpChat>(provider => provider.GetRequiredService<AiRouter>())
            .AddScoped<IAiApplicationReviewer>(provider => provider.GetRequiredService<AiRouter>());
        return services;
    }

    private static InvalidOperationException UnknownProvider(string section, string value) =>
        new($"{section}:Provider has the unknown value '{value}'.");
}
