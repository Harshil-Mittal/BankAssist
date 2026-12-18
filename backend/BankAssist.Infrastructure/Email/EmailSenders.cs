using Amazon.SimpleEmailV2;
using Amazon.SimpleEmailV2.Model;
using BankAssist.Application.Abstractions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace BankAssist.Infrastructure.Email;

internal sealed class SesEmailSender(IAmazonSimpleEmailServiceV2 ses, IOptions<EmailOptions> options) : IEmailSender
{
    private readonly string _from = options.Value.FromAddress
        ?? throw new InvalidOperationException("Email:FromAddress is required when Email:Provider is Ses.");

    public Task SendAsync(string to, string subject, string body, CancellationToken ct) =>
        ses.SendEmailAsync(new SendEmailRequest
        {
            FromEmailAddress = _from,
            Destination = new Destination { ToAddresses = [to] },
            Content = new EmailContent
            {
                Simple = new Message
                {
                    Subject = new Content { Data = subject, Charset = "UTF-8" },
                    Body = new Body { Text = new Content { Data = body, Charset = "UTF-8" } }
                }
            }
        }, ct);
}

/// <summary>Writes each email to a text file, so email can be checked locally without sending anything.</summary>
internal sealed class LocalEmailSender(IOptions<EmailOptions> options, IHostEnvironment environment, TimeProvider time) : IEmailSender
{
    public async Task SendAsync(string to, string subject, string body, CancellationToken ct)
    {
        var folder = Path.GetFullPath(options.Value.LocalPath, environment.ContentRootPath);
        Directory.CreateDirectory(folder);
        var file = Path.Combine(folder, $"{time.GetUtcNow():yyyyMMdd-HHmmss-fff}-{Guid.NewGuid().ToString("N")[..6]}.txt");
        await File.WriteAllTextAsync(file, $"To: {to}\nSubject: {subject}\n\n{body}\n", ct);
    }
}
