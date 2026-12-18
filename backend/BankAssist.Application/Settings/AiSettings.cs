using BankAssist.Application.Abstractions;
using BankAssist.Application.Audit;
using BankAssist.Application.Common;
using BankAssist.Domain.Entities;
using BankAssist.Domain.Enums;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace BankAssist.Application.Settings;

/// <summary>What the server knows about each AI provider. Implemented next to the providers themselves.</summary>
public interface IAiProviderCatalog
{
    /// <summary>The provider used until an administrator chooses one, from the server's configuration.</summary>
    AiProvider Default { get; }
    IReadOnlyList<AiProviderInfo> Describe();
    /// <summary>Sends one short question to the provider, without the fallback, so an administrator sees whether it works.</summary>
    Task<AiTestResult> TestAsync(AiProvider provider, CancellationToken ct);
}

/// <param name="Configured">False when the server lacks what the provider needs, such as an API key.</param>
public sealed record AiProviderInfo(AiProvider Provider, bool Configured, string Model);

public sealed record AiTestResult(AiProvider Provider, bool Succeeded, string Message, string? ModelId, int Milliseconds);

public sealed record AiSettingsDto(AiProvider Provider, DateTime? ChangedAt, string? ChangedBy, IReadOnlyList<AiProviderInfo> Providers);

public sealed record SetAiProviderRequest(AiProvider Provider);

public sealed class SetAiProviderRequestValidator : AbstractValidator<SetAiProviderRequest>
{
    public SetAiProviderRequestValidator() => RuleFor(x => x.Provider).IsInEnum();
}

/// <summary>
/// The AI provider is stored in the database, so an administrator can switch it while the app runs and every
/// server picks up the change with its next AI request.
/// </summary>
public sealed class AiSettingsService(IAppDbContext db, IAiProviderCatalog catalog, AuditLog audit, ICurrentUser user, TimeProvider time)
{
    public const string ProviderKey = "ai.provider";

    public async Task<AiProvider> CurrentAsync(CancellationToken ct)
    {
        var value = await db.AppSettings.AsNoTracking().Where(s => s.Key == ProviderKey).Select(s => s.Value).SingleOrDefaultAsync(ct);
        return Enum.TryParse<AiProvider>(value, out var provider) ? provider : catalog.Default;
    }

    public async Task<AiSettingsDto> GetAsync(CancellationToken ct)
    {
        var setting = await db.AppSettings.AsNoTracking().SingleOrDefaultAsync(s => s.Key == ProviderKey, ct);
        var provider = Enum.TryParse<AiProvider>(setting?.Value, out var stored) ? stored : catalog.Default;
        return new AiSettingsDto(provider, setting?.UpdatedAt, setting?.UpdatedByName, catalog.Describe());
    }

    public async Task<AiSettingsDto> SetAsync(SetAiProviderRequest request, CancellationToken ct)
    {
        var info = catalog.Describe().Single(p => p.Provider == request.Provider);
        if (!info.Configured)
            throw new InvalidInputException(nameof(request.Provider), $"{Name(request.Provider)} is not set up on the server yet, so it cannot be chosen.");

        var setting = await db.AppSettings.SingleOrDefaultAsync(s => s.Key == ProviderKey, ct);
        var previous = Enum.TryParse<AiProvider>(setting?.Value, out var stored) ? stored : catalog.Default;
        if (setting is null) db.AppSettings.Add(setting = new AppSetting { Key = ProviderKey, Value = "" });
        setting.Value = request.Provider.ToString();
        setting.UpdatedAt = time.UtcNow();
        setting.UpdatedByUserId = user.Id;
        setting.UpdatedByName = user.Name;

        audit.Record(AuditActions.AiProviderChanged, $"Switched AI provider from {Name(previous)} to {Name(request.Provider)}");
        await db.SaveChangesAsync(ct);
        return await GetAsync(ct);
    }

    public Task<AiTestResult> TestAsync(SetAiProviderRequest request, CancellationToken ct) => catalog.TestAsync(request.Provider, ct);

    public static string Name(AiProvider provider) => provider switch
    {
        AiProvider.Groq => "Groq",
        AiProvider.Bedrock => "Amazon Bedrock",
        _ => "the sample engine"
    };
}
