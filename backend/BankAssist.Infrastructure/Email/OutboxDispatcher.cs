using BankAssist.Application.Abstractions;
using BankAssist.Application.Common;
using BankAssist.Domain.Enums;
using BankAssist.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BankAssist.Infrastructure.Email;

/// <summary>Sends the emails that are due. A failed one is retried later with growing delays.</summary>
internal sealed class OutboxDispatcher(AppDbContext db, IEmailSender sender, TimeProvider time, ILogger<OutboxDispatcher> logger)
{
    private const int BatchSize = 20;

    public async Task DispatchAsync(CancellationToken ct)
    {
        var now = time.UtcNow();
        var due = await db.OutboxEmails
            .Where(m => m.Status == EmailStatus.Pending && m.NextAttemptAt <= now)
            .OrderBy(m => m.CreatedAt).Take(BatchSize).ToListAsync(ct);

        foreach (var email in due)
        {
            try
            {
                await sender.SendAsync(email.ToAddress, email.Subject, email.Body, ct);
                email.MarkSent(time.UtcNow());
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                email.MarkFailed(ex.Message, time.UtcNow());
                logger.LogWarning(ex, "Email {EmailId} failed on attempt {Attempt}", email.Id, email.Attempts);
            }
            // Saved one by one: a crash part-way through resends at most one email. Not cancellable, because it is already sent.
            await db.SaveChangesAsync(CancellationToken.None);
        }
    }
}

internal sealed class OutboxWorker(IServiceScopeFactory scopes, IOptions<EmailOptions> options, ILogger<OutboxWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Max(1, options.Value.PollSeconds)));
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    await using var scope = scopes.CreateAsyncScope();
                    await scope.ServiceProvider.GetRequiredService<OutboxDispatcher>().DispatchAsync(stoppingToken);
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    // For example, the database is restarting. An escaping exception would stop the whole API.
                    logger.LogError(ex, "The email outbox could not be processed");
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown.
        }
    }
}
