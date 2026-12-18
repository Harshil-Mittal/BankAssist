using System.Text;
using Amazon.SecretsManager;
using Amazon.SecretsManager.Model;
using Microsoft.Extensions.Configuration;

namespace BankAssist.Infrastructure.Configuration;

public static class SecretsManagerExtensions
{
    /// <summary>
    /// Loads one JSON secret, {"DbPassword", "OriginVerify", "Jwt:Key", "Seed:DemoPassword"} and optionally
    /// "Ai:Groq:ApiKey", over the other settings.
    /// Does nothing unless Aws:SecretId is set. A failure stops startup, since the API cannot run without it.
    /// </summary>
    public static void AddSecretsManager(this IConfigurationManager configuration)
    {
        var secretId = configuration["Aws:SecretId"];
        if (string.IsNullOrEmpty(secretId)) return;

        using var client = new AmazonSecretsManagerClient();
        var secret = client.GetSecretValueAsync(new GetSecretValueRequest { SecretId = secretId }).GetAwaiter().GetResult();
        configuration.AddJsonStream(new MemoryStream(Encoding.UTF8.GetBytes(secret.SecretString)));
    }
}
