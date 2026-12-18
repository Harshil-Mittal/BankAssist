using BankAssist.Application.Applications;
using BankAssist.Application.Analytics;
using BankAssist.Application.Assistant;
using BankAssist.Application.Audit;
using BankAssist.Application.Kyc;
using BankAssist.Application.Notifications;
using BankAssist.Application.Products;
using BankAssist.Application.Profile;
using BankAssist.Application.Tickets;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace BankAssist.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services) => services
        .AddSingleton(TimeProvider.System)
        .AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly, ServiceLifetime.Singleton)
        .AddScoped<NotificationPublisher>()
        .AddScoped<NotificationService>()
        .AddScoped<NotificationPreferenceService>()
        .AddScoped<AuditLog>()
        .AddScoped<AuditQueries>()
        .AddScoped<ExportService>()
        .AddScoped<AnalyticsService>()
        .AddScoped<ProfileService>()
        .AddScoped<ProductService>()
        .AddScoped<ApplicationService>()
        .AddScoped<KycService>()
        .AddScoped<TicketService>()
        .AddScoped<TicketAnalysisService>()
        .AddScoped<HelpChatService>()
        .AddScoped<ApplicationAssessmentService>()
        .AddScoped<Settings.AiSettingsService>()
        .AddScoped<Settings.DemoSignInSettings>();
}
