using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;

namespace Almond;

public enum ExecutionMode
{
    Run,
    Auth,
    DryRun,
    TestRegex
}

public sealed record ConfigurationValidationResult(IReadOnlyList<string> Errors)
{
    public bool IsValid => Errors.Count == 0;
}

internal static class ConfigurationValidator
{
    private static readonly string[] RegexKeys =
    [
        Configuration.AmountRegex,
        Configuration.TitleRegex,
        Configuration.AccountRegex
    ];

    public static ConfigurationValidationResult Validate(IConfiguration configuration, ExecutionMode mode)
    {
        var errors = new List<string>();

        switch (mode)
        {
            case ExecutionMode.Auth:
                RequireKeys(configuration, errors, Configuration.EmailClientId, Configuration.EmailClientSecret);
                break;

            case ExecutionMode.TestRegex:
                ValidateRegexKeys(configuration, errors);
                ValidateAccountMap(configuration, errors);
                break;

            case ExecutionMode.DryRun:
                RequireKeys(configuration, errors,
                    Configuration.EmailQuery,
                    Configuration.EmailClientId,
                    Configuration.EmailClientSecret);
                ValidateRegexKeys(configuration, errors);
                ValidateAccountMap(configuration, errors);
                break;

            case ExecutionMode.Run:
            default:
                // EMAIL_TOKEN is intentionally omitted until --auth mode lands in #12
                // so first-time local OAuth setup remains unbroken.
                RequireKeys(configuration, errors,
                    Configuration.EmailQuery,
                    Configuration.EmailClientId,
                    Configuration.EmailClientSecret,
                    Configuration.NotificationToken,
                    Configuration.NotificationDestination);
                ValidateRegexKeys(configuration, errors);
                ValidateAccountMap(configuration, errors);
                break;
        }

        return new ConfigurationValidationResult(errors);
    }

    private static void RequireKeys(IConfiguration configuration, List<string> errors, params string[] keys)
    {
        foreach (var key in keys)
        {
            if (string.IsNullOrWhiteSpace(configuration[key]))
                errors.Add($"Missing required configuration key: {key}");
        }
    }

    private static void ValidateRegexKeys(IConfiguration configuration, List<string> errors)
    {
        foreach (var key in RegexKeys)
        {
            var pattern = configuration[key];
            if (string.IsNullOrWhiteSpace(pattern))
            {
                errors.Add($"Missing required configuration key: {key}");
                continue;
            }

            try
            {
                _ = new Regex(pattern, RegexOptions.Compiled | RegexOptions.Singleline);
            }
            catch (ArgumentException ex)
            {
                errors.Add($"Invalid regex pattern for '{key}': {ex.Message}");
            }
        }
    }

    private static void ValidateAccountMap(IConfiguration configuration, List<string> errors)
    {
        var accountMapJson = configuration[Configuration.AccountMap];
        if (string.IsNullOrWhiteSpace(accountMapJson))
            return;

        try
        {
            var parsed = JsonSerializer.Deserialize<Dictionary<string, string>>(accountMapJson);
            if (parsed is null)
            {
                errors.Add($"Invalid JSON for '{Configuration.AccountMap}': must be a JSON object mapping account identifiers to names.");
                return;
            }

            if (parsed.Values.Any(value => value is null))
                errors.Add($"Invalid JSON for '{Configuration.AccountMap}': values must be non-null strings.");
        }
        catch (JsonException ex)
        {
            errors.Add($"Invalid JSON for '{Configuration.AccountMap}': {ex.Message}");
        }
    }
}
