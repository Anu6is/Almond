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
                ValidateCashewEndpoint(configuration, errors);
                break;

            case ExecutionMode.DryRun:
                RequireKeys(configuration, errors,
                    Configuration.EmailQuery,
                    Configuration.EmailClientId,
                    Configuration.EmailClientSecret);
                ValidateRegexKeys(configuration, errors);
                ValidateAccountMap(configuration, errors);
                ValidateCashewEndpoint(configuration, errors);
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
                ValidateCashewEndpoint(configuration, errors);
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
        var missing = RegexKeys.Where(key => string.IsNullOrWhiteSpace(configuration[key])).ToArray();
        if (missing.Length > 0)
        {
            errors.AddRange(missing.Select(key => $"Missing required configuration key: {key}"));
            return;
        }

        // CashewFormatter concatenates the fragments, so a fragment such as "?\\s+at" can be
        // valid only in combination. Validate exactly what will run.
        var combinedError = GetRegexError(string.Concat(RegexKeys.Select(key => configuration[key])));
        if (combinedError is null)
            return;

        var fragmentErrors = RegexKeys
            .Select(key => (Key: key, Error: GetRegexError(configuration[key]!)))
            .Where(fragment => fragment.Error is not null)
            .Select(fragment => $"Invalid regex pattern for '{fragment.Key}': {fragment.Error}")
            .ToList();

        if (fragmentErrors.Count == 0)
            fragmentErrors.Add($"Invalid combined regex ({string.Join(" + ", RegexKeys)}): {combinedError}");

        errors.AddRange(fragmentErrors);
    }

    private static string? GetRegexError(string pattern)
    {
        try
        {
            _ = new Regex(pattern, RegexOptions.Singleline);
            return null;
        }
        catch (ArgumentException ex)
        {
            return ex.Message;
        }
    }

    private static void ValidateCashewEndpoint(IConfiguration configuration, List<string> errors)
    {
        if (configuration.GetCashewEndpoint() is not (Configuration.DefaultCashewEndpoint or Configuration.ReviewCashewEndpoint))
        {
            errors.Add($"Invalid value for '{Configuration.CashewEndpoint}': use '{Configuration.DefaultCashewEndpoint}' or '{Configuration.ReviewCashewEndpoint}'.");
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