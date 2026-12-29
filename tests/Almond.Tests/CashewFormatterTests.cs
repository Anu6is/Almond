using Almond.Contracts;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace Almond.Tests;

public class CashewFormatterTests
{
    private const string DefaultAmountPattern = @"(?:for |made.*?for )\$(\d+(?:\.\d{2})?)\s+\w+";
    private const string DefaultTitlePattern = @".*?at\s+(.+?)\s+on";
    private const string DefaultAccountPattern = @".*?(?:Credit Card|card) \*{3}(\d+)";

    private static CashewFormatter CreateFormatter(
        string? accountMap = "{\"1234\": \"Chase\", \"5678\": \"VISA\"}",
        string amountPattern = DefaultAmountPattern,
        string titlePattern = DefaultTitlePattern,
        string accountPattern = DefaultAccountPattern)
    {
        var values = new Dictionary<string, string?>
        {
            [Configuration.AmountRegex] = amountPattern,
            [Configuration.TitleRegex] = titlePattern,
            [Configuration.AccountRegex] = accountPattern,
            [Configuration.AccountMap] = accountMap
        };

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(values)
            .Build();

        return new CashewFormatter(configuration, NullLogger<CashewFormatter>.Instance);
    }

    [Fact]
    public void ExtractAppLinkProperties_ValidEmailWithMappedAccount_ReturnsMappedProperties()
    {
        var formatter = CreateFormatter();
        var emailBody = "A purchase was made for $42.50 USD at Coffee & Tea Co. on 2026-12-29 using your Credit Card ***1234.";

        var result = formatter.ExtractAppLinkProperties(emailBody);

        Assert.NotNull(result);
        Assert.Equal("42.50", result.Amount);
        Assert.Equal("Coffee & Tea Co.", result.Title);
        Assert.Equal("Chase", result.Account);
    }

    [Fact]
    public void ExtractAppLinkProperties_UnmappedAccount_FallsBackToCapturedDigits()
    {
        var formatter = CreateFormatter();
        var emailBody = "A charge for $19.99 USD at Corner Store on 2026-12-29 on your card ***9999.";

        var result = formatter.ExtractAppLinkProperties(emailBody);

        Assert.NotNull(result);
        Assert.Equal("19.99", result.Amount);
        Assert.Equal("Corner Store", result.Title);
        Assert.Equal("9999", result.Account);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ExtractAppLinkProperties_EmptyAccountMap_FallsBackToCapturedDigits(string? accountMap)
    {
        var formatter = CreateFormatter(accountMap: accountMap);
        var emailBody = "A charge for $10.00 USD at Bakery on 2026-12-29 on your card ***5678.";

        var result = formatter.ExtractAppLinkProperties(emailBody);

        Assert.NotNull(result);
        Assert.Equal("10.00", result.Amount);
        Assert.Equal("Bakery", result.Title);
        Assert.Equal("5678", result.Account);
    }

    [Fact]
    public void ExtractAppLinkProperties_NonMatchingEmail_ReturnsNull()
    {
        var formatter = CreateFormatter();

        var result = formatter.ExtractAppLinkProperties("Your monthly statement is ready to view.");

        Assert.Null(result);
    }

    [Fact]
    public void Constructor_InvalidAccountMapJson_ThrowsJsonException()
    {
        Assert.Throws<System.Text.Json.JsonException>(() => CreateFormatter(accountMap: "{invalid-json"));
    }

    [Fact]
    public void Constructor_NullAccountMapJson_ThrowsInvalidOperationException()
    {
        Assert.Throws<InvalidOperationException>(() => CreateFormatter(accountMap: "null"));
    }

    [Fact]
    public void ExtractAppLinkProperties_ReusesAccountMapDeserializedAtConstruction()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [Configuration.AmountRegex] = DefaultAmountPattern,
                [Configuration.TitleRegex] = DefaultTitlePattern,
                [Configuration.AccountRegex] = DefaultAccountPattern,
                [Configuration.AccountMap] = "{\"1234\": \"Chase\"}"
            })
            .Build();

        var formatter = new CashewFormatter(configuration, NullLogger<CashewFormatter>.Instance);
        configuration[Configuration.AccountMap] = "{invalid-json-after-construction";

        var emailBody = "A purchase was made for $42.50 USD at Coffee Shop on 2026-12-29 using your Credit Card ***1234.";
        var first = formatter.ExtractAppLinkProperties(emailBody);
        var second = formatter.ExtractAppLinkProperties(emailBody);

        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.Equal("Chase", first.Account);
        Assert.Equal("Chase", second.Account);
    }

    [Fact]
    public void ExtractAppLinkProperties_NonMatchingEmail_LogsSanitizedWarningWithoutRawBody()
    {
        var logger = new TestLogger<CashewFormatter>();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [Configuration.AmountRegex] = DefaultAmountPattern,
                [Configuration.TitleRegex] = DefaultTitlePattern,
                [Configuration.AccountRegex] = DefaultAccountPattern,
                [Configuration.AccountMap] = "{\"1234\": \"Chase\"}"
            })
            .Build();

        var formatter = new CashewFormatter(configuration, logger);
        const string sensitiveBody = "Private statement secret text 987654";

        var result = formatter.ExtractAppLinkProperties(sensitiveBody);

        Assert.Null(result);
        var warning = Assert.Single(logger.Entries, e => e.Level == Microsoft.Extensions.Logging.LogLevel.Warning);
        Assert.Contains(sensitiveBody.Length.ToString(), warning.Message);
        Assert.DoesNotContain(sensitiveBody, warning.Message);
    }
}
