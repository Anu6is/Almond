using Almond.Contracts;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Almond.Tests;

public class CliModesTests
{
    private const string DefaultAmountPattern = @"(?:for |made.*?for )\$(\d+(?:\.\d{2})?)\s+\w+";
    private const string DefaultTitlePattern = @".*?at\s+(.+?)\s+on";
    private const string DefaultAccountPattern = @".*?(?:Credit Card|card) \*{3}(\d+)";

    private sealed class FakeEmailService(Email[] emails, bool initialized = true) : IEmailService
    {
        public int InitializeCalls { get; private set; }
        public int FetchCalls { get; private set; }
        public List<string> MarkedAsReadIds { get; } = [];

        public ValueTask<bool> InitializeAsync()
        {
            InitializeCalls++;
            return ValueTask.FromResult(initialized);
        }

        public ValueTask<Email[]> FetchEmailsAsync()
        {
            FetchCalls++;
            return ValueTask.FromResult(emails);
        }

        public ValueTask MarkAsReadAsync(string emailId)
        {
            MarkedAsReadIds.Add(emailId);
            return ValueTask.CompletedTask;
        }
    }

    private sealed class FakeNotificationService : INotificationService
    {
        public int PublishCalls { get; private set; }
        public List<Email> PublishedEmails { get; } = [];

        public ValueTask<IEnumerable<Email>> PublishAsync(Email[] emails)
        {
            PublishCalls++;
            PublishedEmails.AddRange(emails);
            return ValueTask.FromResult<IEnumerable<Email>>(emails);
        }
    }

    private static ServiceProvider BuildTestServices(
        Dictionary<string, string?> configValues,
        FakeEmailService emailService,
        FakeNotificationService notificationService,
        ILogger<AlmondAlerts>? alertsLogger = null)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(configValues)
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddSingleton<IEmailService>(emailService);
        services.AddSingleton<INotificationService>(notificationService);
        services.AddSingleton<INotificationFormatter>(sp =>
            new CashewFormatter(sp.GetRequiredService<IConfiguration>(), NullLogger<CashewFormatter>.Instance));
        services.AddSingleton(alertsLogger ?? NullLogger<AlmondAlerts>.Instance);
        services.AddSingleton<AlmondAlerts>();
        return services.BuildServiceProvider();
    }

    private static Dictionary<string, string?> FullRunConfig() => new()
    {
        [Configuration.EmailQuery] = "is:unread from:alerts@bank.example",
        [Configuration.EmailClientId] = "client-id.apps.googleusercontent.com",
        [Configuration.EmailClientSecret] = "client-secret",
        [Configuration.NotificationToken] = "notif-token",
        [Configuration.NotificationDestination] = "user@example.com",
        [Configuration.AmountRegex] = DefaultAmountPattern,
        [Configuration.TitleRegex] = DefaultTitlePattern,
        [Configuration.AccountRegex] = DefaultAccountPattern,
        [Configuration.AccountMap] = "{\"1234\":\"Chase\"}"
    };

    [Fact]
    public void TryParse_NoArguments_SelectsDefaultRunMode()
    {
        var ok = CliOptions.TryParse([], out var options, out var error);

        Assert.True(ok);
        Assert.Null(error);
        Assert.NotNull(options);
        Assert.Equal(ExecutionMode.Run, options.Mode);
        Assert.False(options.ShowHelp);
    }

    [Theory]
    [InlineData("--test-regex", "sample.txt")]
    [InlineData("--test-regex=sample.txt")]
    public void TryParse_TestRegexForms_ParsesSampleFilePath(params string[] args)
    {
        var ok = CliOptions.TryParse(args, out var options, out var error);

        Assert.True(ok);
        Assert.Null(error);
        Assert.NotNull(options);
        Assert.Equal(ExecutionMode.TestRegex, options.Mode);
        Assert.Equal("sample.txt", options.SampleFilePath);
    }

    [Theory]
    [InlineData("--unknown")]
    [InlineData("--test-regex")]
    [InlineData("--test-regex=")]
    [InlineData("--test-regex", "--dry-run")]
    [InlineData("--dry-run", "--test-regex", "sample.txt")]
    [InlineData("--test-regex", "a.txt", "b.txt")]
    public async Task RunAsync_InvalidArguments_ReturnsOneWithoutBuildingServices(params string[] args)
    {
        var factoryCalled = false;
        using var stdout = new StringWriter();
        using var stderr = new StringWriter();

        var exitCode = await CliRunner.RunAsync(
            args,
            _ =>
            {
                factoryCalled = true;
                throw new InvalidOperationException("Services must not be constructed for invalid CLI arguments.");
            },
            stdout,
            stderr);

        Assert.Equal(1, exitCode);
        Assert.False(factoryCalled);
        Assert.Contains("Usage:", stderr.ToString());
    }

    [Fact]
    public async Task RunAsync_DefaultNoArgs_PublishesNotificationsAndMarksEmailsAsRead()
    {
        var emailService = new FakeEmailService(
        [
            new Email("msg-1", "A purchase was made for $42.50 USD at Coffee & Tea Co. on 2026-12-29 using your Credit Card ***1234.")
        ]);
        var notificationService = new FakeNotificationService();
        using var stdout = new StringWriter();
        using var stderr = new StringWriter();

        var exitCode = await CliRunner.RunAsync(
            [],
            _ => BuildTestServices(FullRunConfig(), emailService, notificationService),
            stdout,
            stderr);

        Assert.Equal(0, exitCode);
        Assert.Equal(1, emailService.InitializeCalls);
        Assert.Equal(1, emailService.FetchCalls);
        Assert.Equal(1, notificationService.PublishCalls);
        Assert.Equal(["msg-1"], emailService.MarkedAsReadIds);
    }

    [Fact]
    public async Task RunAsync_DryRun_FetchesAndPrintsAppLinksWithoutPublishingOrMarkingAsRead()
    {
        var configValues = FullRunConfig();
        configValues.Remove(Configuration.NotificationToken);
        configValues.Remove(Configuration.NotificationDestination);

        var logger = new TestLogger<AlmondAlerts>();
        const string unmatchedSecretBody = "Unmatched statement text 999888";
        var emailService = new FakeEmailService(
        [
            new Email("msg-10", "A purchase was made for $42.50 USD at Coffee & Tea Co. on 2026-12-29 using your Credit Card ***1234."),
            new Email("msg-11", unmatchedSecretBody)
        ]);
        var notificationService = new FakeNotificationService();
        using var stdout = new StringWriter();
        using var stderr = new StringWriter();

        var exitCode = await CliRunner.RunAsync(
            ["--dry-run"],
            _ => BuildTestServices(configValues, emailService, notificationService, logger),
            stdout,
            stderr);

        Assert.Equal(0, exitCode);
        Assert.Equal("", stderr.ToString());
        Assert.Equal(1, emailService.InitializeCalls);
        Assert.Equal(1, emailService.FetchCalls);
        Assert.Equal(0, notificationService.PublishCalls);
        Assert.Empty(emailService.MarkedAsReadIds);

        var output = stdout.ToString();
        Assert.Contains("[msg-10] https://cashewapp.web.app/addTransaction?amount=-42.50&title=Coffee%20%26%20Tea%20Co.&account=Chase", output);
        Assert.DoesNotContain("msg-11", output);

        var warning = Assert.Single(logger.Entries, e => e.Level == LogLevel.Warning);
        Assert.Contains("msg-11", warning.Message);
        Assert.DoesNotContain(unmatchedSecretBody, warning.Message);
    }

    [Fact]
    public async Task RunAsync_TestRegex_FormatsSampleEmailFileWithoutTouchingEmailOrNotificationServices()
    {
        var tempFile = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(
                tempFile,
                "A purchase was made for $18.75 USD at Corner Bakery on 2026-12-30 using your Credit Card ***1234.");

            var regexOnlyConfig = new Dictionary<string, string?>
            {
                [Configuration.AmountRegex] = DefaultAmountPattern,
                [Configuration.TitleRegex] = DefaultTitlePattern,
                [Configuration.AccountRegex] = DefaultAccountPattern,
                [Configuration.AccountMap] = "{\"1234\":\"Chase\"}"
            };

            var emailService = new FakeEmailService([]);
            var notificationService = new FakeNotificationService();
            using var stdout = new StringWriter();
            using var stderr = new StringWriter();

            var exitCode = await CliRunner.RunAsync(
                ["--test-regex", tempFile],
                _ => BuildTestServices(regexOnlyConfig, emailService, notificationService),
                stdout,
                stderr);

            Assert.Equal(0, exitCode);
            Assert.Equal("", stderr.ToString());
            Assert.Equal(0, emailService.InitializeCalls);
            Assert.Equal(0, emailService.FetchCalls);
            Assert.Equal(0, notificationService.PublishCalls);

            var output = stdout.ToString();
            Assert.Contains("Amount: 18.75", output);
            Assert.Contains("Title: Corner Bakery", output);
            Assert.Contains("Account: Chase", output);
            Assert.Contains("AppLink: https://cashewapp.web.app/addTransaction?amount=-18.75&title=Corner%20Bakery&account=Chase", output);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task RunAsync_TestRegexWithMissingOrNonMatchingFile_ReturnsOne()
    {
        var regexOnlyConfig = new Dictionary<string, string?>
        {
            [Configuration.AmountRegex] = DefaultAmountPattern,
            [Configuration.TitleRegex] = DefaultTitlePattern,
            [Configuration.AccountRegex] = DefaultAccountPattern
        };

        using var missingOut = new StringWriter();
        using var missingErr = new StringWriter();
        var missingPath = Path.Combine(Path.GetTempPath(), $"almond-missing-{Guid.NewGuid():N}.txt");

        var missingCode = await CliRunner.RunAsync(
            ["--test-regex", missingPath],
            _ => BuildTestServices(regexOnlyConfig, new FakeEmailService([]), new FakeNotificationService()),
            missingOut,
            missingErr);

        Assert.Equal(1, missingCode);
        Assert.Contains("Sample email file not found", missingErr.ToString());

        var tempFile = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(tempFile, "Your monthly statement is ready.");
            using var noMatchOut = new StringWriter();
            using var noMatchErr = new StringWriter();

            var noMatchCode = await CliRunner.RunAsync(
                ["--test-regex", tempFile],
                _ => BuildTestServices(regexOnlyConfig, new FakeEmailService([]), new FakeNotificationService()),
                noMatchOut,
                noMatchErr);

            Assert.Equal(1, noMatchCode);
            Assert.Contains("No transaction match found", noMatchErr.ToString());
        }
        finally
        {
            File.Delete(tempFile);
        }
    }
}
