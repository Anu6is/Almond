using Almond.Contracts;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Almond;

public static class Configuration
{
    public const string ApplicationName = "Almond";
    public const string EmailQuery = "EMAIL_QUERY";
    public const string EmailToken = "EMAIL_TOKEN";
    public const string EmailClientId = "EMAIL_CLIENT_ID";
    public const string EmailClientSecret = "EMAIL_CLIENT_SECRET";
    public const string NotificationToken = "NOTIFICATION_TOKEN";
    public const string NotificationDestination = "NOTIFICATION_DESTINATION";
    public const string TitleRegex = "REGEX_PATTERN_TITLE";
    public const string AmountRegex = "REGEX_PATTERN_AMOUNT";
    public const string AccountRegex = "REGEX_PATTERN_ACCOUNT";
    public const string AccountMap = "ACCOUNT_MAP";
    public const string CashewEndpoint = "CASHEW_ENDPOINT";
    public const string CurrencySymbol = "CURRENCY_SYMBOL";
    public const string NotificationTitleTemplate = "NOTIFICATION_TITLE_TEMPLATE";
    public const string NotificationBodyTemplate = "NOTIFICATION_BODY_TEMPLATE";

    public const string DefaultCashewEndpoint = "addTransaction";
    public const string ReviewCashewEndpoint = "addTransactionRoute";
    public const string DefaultCurrencySymbol = "$";
    public const string DefaultTitleTemplate = "New Credit Card Transaction - {currency}{amount}";
    public const string DefaultBodyTemplate = "Purchase made at {title}";

    // GitHub Actions passes unset variables as empty strings, so blank means "use the default".
    public static string GetOrDefault(this IConfiguration configuration, string key, string fallback) =>
        configuration[key] is { } value && !string.IsNullOrWhiteSpace(value) ? value : fallback;

    public static string GetCashewEndpoint(this IConfiguration configuration) =>
        configuration.GetOrDefault(CashewEndpoint, DefaultCashewEndpoint).Trim().TrimStart('/');

    public static IServiceCollection ConfigureServices(this IServiceCollection services)
    {
        var configuration = new ConfigurationBuilder()
                .SetBasePath(Directory.GetCurrentDirectory())
                .AddJsonFile("appsettings.json", optional: true, reloadOnChange: true)
                .AddJsonFile("appsettings.Development.json", optional: true, reloadOnChange: true)
                .AddEnvironmentVariables()
                .Build();

        services.AddSingleton<AlmondAlerts>()
                .AddSingleton<IConfiguration>(configuration)
                .AddSingleton<INotificationFormatter, CashewFormatter>()
                .AddLogging(options =>
                {
                    options.ClearProviders();
                    options.AddConsole();
                });

        return services;
    }

    public static IServiceCollection AddDefaultServices(this IServiceCollection services)
    {
        services.AddSingleton<IEmailService, DefaultMailService>()
                .AddHttpClient<INotificationService, DefaultNotificationService>(client =>
                {
                    client.BaseAddress = new Uri(DefaultNotificationService.BaseUrl);
                });

        return services;
    }
}