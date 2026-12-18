using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using BankAssist.Application.Abstractions;
using BankAssist.Application.Common;
using BankAssist.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.OpenApi;

namespace BankAssist.Api.Infrastructure;

internal static class ApiServices
{
    public static IServiceCollection AddApi(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, CurrentUser>();
        services.AddProblemDetails();
        services.AddExceptionHandler<GlobalExceptionHandler>();
        services.AddControllers(options => options.Filters.Add<ValidationFilter>())
            .AddJsonOptions(options =>
            {
                options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false));
                // Serializer messages name internal .NET types, so send a general message instead.
                options.AllowInputFormatterExceptionMessages = false;
            });

        services.AddAuthorizationBuilder()
            .AddPolicy(Policies.Customer, policy => policy.RequireRole(Roles.Customer))
            .AddPolicy(Policies.Staff, policy => policy.RequireRole(Roles.Agent, Roles.Admin))
            .AddPolicy(Policies.Admin, policy => policy.RequireRole(Roles.Admin))
            // An endpoint is private unless it says otherwise.
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

        services.AddCors(options => options.AddDefaultPolicy(policy => policy
            .WithOrigins(configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [])
            .AllowAnyHeader().AllowAnyMethod().AllowCredentials()));

        services.Configure<ForwardedHeadersOptions>(options =>
        {
            // Two trusted hops add to X-Forwarded-For: CloudFront (the client's address) and nginx (CloudFront's).
            // Taking exactly two means that addresses a client invents are never reached.
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor;
            options.ForwardLimit = 2;
            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();
        });

        services.AddHealthChecks().AddDbContextCheck<AppDbContext>(tags: ["ready"]);
        services.AddApiRateLimits();
        services.AddSwagger();
        return services;
    }

    private static void AddApiRateLimits(this IServiceCollection services) => services.AddRateLimiter(options =>
    {
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        options.OnRejected = async (context, _) =>
        {
            if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                context.HttpContext.Response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString();
            await context.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>().TryWriteAsync(new()
            {
                HttpContext = context.HttpContext,
                ProblemDetails = { Status = 429, Title = "Too many requests.", Detail = "Please wait a minute and try again." }
            });
        };

        static string Ip(HttpContext context) => context.Connection.RemoteIpAddress?.ToString() ?? "unknown";

        void Add(string policy, string setting, Func<HttpContext, string> key) => options.AddPolicy(policy, context =>
            RateLimitPartition.GetFixedWindowLimiter(key(context), _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = context.RequestServices.GetRequiredService<IConfiguration>().GetValue($"RateLimiting:{setting}", 10),
                Window = TimeSpan.FromMinutes(1)
            }));

        Add(RateLimits.Login, "LoginPerMinute", Ip);
        Add(RateLimits.Session, "SessionPerMinute", Ip);
        Add(RateLimits.Ai, "AiPerMinute", context => context.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value ?? Ip(context));
    });

    private static void AddSwagger(this IServiceCollection services) => services.AddSwaggerGen(options =>
    {
        options.SwaggerDoc("v1", new OpenApiInfo
        {
            Title = "BankAssist API",
            Version = "v1",
            Description = "Banking applications, KYC and AI-assisted customer support. Sign in with auth/login, then paste the access token under Authorize.",
            Contact = new OpenApiContact { Name = "Harshil Mittal" }
        });
        options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http, Scheme = "bearer", BearerFormat = "JWT", Description = "Access token from auth/login"
        });
        options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference("Bearer", document)] = []
        });
        options.SupportNonNullableReferenceTypes();
        options.IncludeXmlComments(typeof(Program).Assembly);
    });
}
