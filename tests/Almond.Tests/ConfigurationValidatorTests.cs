using Microsoft.Extensions.Configuration;

namespace Almond.Tests;

public class ConfigurationValidatorTests
{
    private static IConfiguration BuildConfig(Dictionary<string, string?> values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build();

    private static Dictionary<string, string?> ValidRunValues() => new()
    {
        [Configuration.EmailQuery] = "is:unread from:alerts@bank.example",
        [Configuration.EmailClientId] = "client-id.apps.googleusercontent.com",
        [Configuration.EmailClientSecret] = "client-secret",
        [Configuration.NotificationToken] = "notif-token",
        [Configuration.NotificationDestination] = "user@example.com",
        [Configuration.AmountRegex] = @"\$(\d+(?:\.\d{2})?)",
        [Configuration.TitleRegex] = @"at\s+(.+?)\s+on",
        [Configuration.AccountRegex] = @"card\s+\*{3}(\d+)",
        [Configuration.AccountMap] = "{\"1234\":\"Chase\"}"
    };

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("{\"1234\":\"Chase\"}")]
    public void Validate_RunModeWithValidConfigAndOptionalAccountMap_ReturnsValid(string? accountMap)
    {
        var values = ValidRunValues();
        values[Configuration.AccountMap] = accountMap;

        var result = ConfigurationValidator.Validate(BuildConfig(values), ExecutionMode.Run);

        Assert.True(result.IsValid);
        Assert.Empty(result.Errors);
    }

    [Fact]
    public void Validate_RunModeMissingAllRequiredKeys_ReportsEveryMissingKey()
    {
        var result = ConfigurationValidator.Validate(BuildConfig([]), ExecutionMode.Run);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains(Configuration.EmailQuery));
        Assert.Contains(result.Errors, e => e.Contains(Configuration.EmailClientId));
        Assert.Contains(result.Errors, e => e.Contains(Configuration.EmailClientSecret));
        Assert.Contains(result.Errors, e => e.Contains(Configuration.NotificationToken));
        Assert.Contains(result.Errors, e => e.Contains(Configuration.NotificationDestination));
        Assert.Contains(result.Errors, e => e.Contains(Configuration.AmountRegex));
        Assert.Contains(result.Errors, e => e.Contains(Configuration.TitleRegex));
        Assert.Contains(result.Errors, e => e.Contains(Configuration.AccountRegex));
        Assert.DoesNotContain(result.Errors, e => e.Contains(Configuration.EmailToken));
        Assert.DoesNotContain(result.Errors, e => e.Contains(Configuration.AccountMap));
    }

    [Fact]
    public void Validate_AuthMode_RequiresOnlyEmailClientCredentials()
    {
        var config = BuildConfig(new Dictionary<string, string?>
        {
            [Configuration.EmailClientId] = "client-id",
            [Configuration.EmailClientSecret] = "client-secret"
        });

        var result = ConfigurationValidator.Validate(config, ExecutionMode.Auth);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void Validate_TestRegexMode_RequiresOnlyRegexKeysAndValidatesAccountMap()
    {
        var validConfig = BuildConfig(new Dictionary<string, string?>
        {
            [Configuration.AmountRegex] = @"\$(\d+)",
            [Configuration.TitleRegex] = @"at\s+(.+)",
            [Configuration.AccountRegex] = @"card\s+(\d+)"
        });

        Assert.True(ConfigurationValidator.Validate(validConfig, ExecutionMode.TestRegex).IsValid);

        var invalidMapConfig = BuildConfig(new Dictionary<string, string?>
        {
            [Configuration.AmountRegex] = @"\$(\d+)",
            [Configuration.TitleRegex] = @"at\s+(.+)",
            [Configuration.AccountRegex] = @"card\s+(\d+)",
            [Configuration.AccountMap] = "{bad-json"
        });

        var result = ConfigurationValidator.Validate(invalidMapConfig, ExecutionMode.TestRegex);
        Assert.False(result.IsValid);
        Assert.Single(result.Errors);
        Assert.Contains(Configuration.AccountMap, result.Errors[0]);
    }

    [Fact]
    public void Validate_DryRunMode_DoesNotRequireNotificationKeys()
    {
        var values = ValidRunValues();
        values.Remove(Configuration.NotificationToken);
        values.Remove(Configuration.NotificationDestination);

        var result = ConfigurationValidator.Validate(BuildConfig(values), ExecutionMode.DryRun);

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData("{invalid")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{\"1234\": null}")]
    [InlineData("{\"1234\": 5678}")]
    public void Validate_InvalidAccountMapJson_ReportsAccountMapKey(string accountMapJson)
    {
        var values = ValidRunValues();
        values[Configuration.AccountMap] = accountMapJson;

        var result = ConfigurationValidator.Validate(BuildConfig(values), ExecutionMode.Run);

        Assert.False(result.IsValid);
        var error = Assert.Single(result.Errors);
        Assert.Contains(Configuration.AccountMap, error);
    }

    [Theory]
    [InlineData(Configuration.AmountRegex)]
    [InlineData(Configuration.TitleRegex)]
    [InlineData(Configuration.AccountRegex)]
    public void Validate_InvalidRegexPattern_ReportsExactOffendingKey(string key)
    {
        var values = ValidRunValues();
        values[key] = "[unclosed-group(";

        var result = ConfigurationValidator.Validate(BuildConfig(values), ExecutionMode.Run);

        Assert.False(result.IsValid);
        var error = Assert.Single(result.Errors);
        Assert.Contains(key, error);
    }

    [Fact]
    public void Validate_MultipleErrors_CollectsAllErrorsWithoutLeakingSecrets()
    {
        var values = ValidRunValues();
        values[Configuration.NotificationToken] = "";
        values[Configuration.EmailClientSecret] = "super-secret-value";
        values[Configuration.TitleRegex] = "(";
        values[Configuration.AccountMap] = "{oops";

        var result = ConfigurationValidator.Validate(BuildConfig(values), ExecutionMode.Run);

        Assert.False(result.IsValid);
        Assert.Equal(3, result.Errors.Count);
        Assert.Contains(result.Errors, e => e.Contains(Configuration.NotificationToken));
        Assert.Contains(result.Errors, e => e.Contains(Configuration.TitleRegex));
        Assert.Contains(result.Errors, e => e.Contains(Configuration.AccountMap));
        Assert.All(result.Errors, e => Assert.DoesNotContain("super-secret-value", e));
    }
}
