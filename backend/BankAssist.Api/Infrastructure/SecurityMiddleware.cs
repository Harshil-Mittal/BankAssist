using System.Security.Cryptography;
using System.Text;

namespace BankAssist.Api.Infrastructure;

internal static class SecurityMiddleware
{
    private const string OriginVerifyHeader = "X-Origin-Verify";

    public static IApplicationBuilder UseSecurityHeaders(this WebApplication app) => app.Use((context, next) =>
    {
        var headers = context.Response.Headers;
        headers.XContentTypeOptions = "nosniff";
        headers.XFrameOptions = "DENY";
        headers["Referrer-Policy"] = "no-referrer";
        headers.CacheControl = "no-store";
        // Set directly, because UseHsts skips requests that reach the API over the CloudFront-to-origin HTTP hop.
        if (!app.Environment.IsDevelopment()) headers.StrictTransportSecurity = "max-age=31536000; includeSubDomains";
        // Swagger UI and the local file viewer need to load their own content.
        if (context.Request.Path.StartsWithSegments("/api") && !context.Request.Path.StartsWithSegments("/api/v1/files"))
            headers.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";
        return next();
    });

    /// <summary>
    /// When OriginVerify is set, accepts only requests that carry the secret header CloudFront adds.
    /// This stops callers from going around CloudFront, and so around HTTPS, by using the Elastic Beanstalk address.
    /// </summary>
    public static IApplicationBuilder UseOriginVerification(this WebApplication app)
    {
        var secret = app.Configuration["OriginVerify"];
        if (string.IsNullOrEmpty(secret)) return app;

        var expected = Encoding.UTF8.GetBytes(secret);
        return app.Use(async (context, next) =>
        {
            var actual = Encoding.UTF8.GetBytes(context.Request.Headers[OriginVerifyHeader].ToString());
            if (context.Request.Path.StartsWithSegments("/health") || CryptographicOperations.FixedTimeEquals(actual, expected))
                await next(context);
            else
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
        });
    }
}
