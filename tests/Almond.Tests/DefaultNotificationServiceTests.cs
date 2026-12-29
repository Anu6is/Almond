using System.Net;
using Almond.Contracts;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Almond.Tests;

public class DefaultNotificationServiceTests
{
    private sealed class RecordingHandler(Func<HttpRequestMessage, HttpResponseMessage>? responder = null) : HttpMessageHandler
    {
        public List<string[]> AccessTokenHeaders { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var values = request.Headers.TryGetValues("Access-Token", out var headerValues)
                ? headerValues.ToArray()
                : [];
            AccessTokenHeaders.Add(values);

            var response = responder?.Invoke(request) ?? new HttpResponseMessage(HttpStatusCode.OK);
            return Task.FromResult(response);
        }
    }

    private sealed class StubFormatter(AppLinkProperties? result = null) : INotificationFormatter
    {
        public AppLinkProperties? ExtractAppLinkProperties(string text) => result;
    }

    [Fact]
    public async Task PublishAsync_CalledMultipleTimes_SetsSingleAccessTokenHeaderPerRequestWithoutMutatingDefaults()
    {
        var handler = new RecordingHandler();
        using var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri(DefaultNotificationService.BaseUrl)
        };

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [Configuration.NotificationToken] = "token-123",
                [Configuration.NotificationDestination] = "user@example.com"
            })
            .Build();

        var service = new DefaultNotificationService(
            httpClient,
            new StubFormatter(new AppLinkProperties("15.00", "Coffee Shop", "Chase")),
            configuration,
            NullLogger<DefaultNotificationService>.Instance);

        var firstBatch = await service.PublishAsync([new Email("1", "body-1")]);
        var secondBatch = await service.PublishAsync([new Email("2", "body-2")]);

        Assert.Single(firstBatch);
        Assert.Single(secondBatch);
        Assert.False(httpClient.DefaultRequestHeaders.Contains("Access-Token"));
        Assert.Equal(2, handler.AccessTokenHeaders.Count);
        Assert.All(handler.AccessTokenHeaders, values => Assert.Equal(["token-123"], values));
    }

    [Fact]
    public async Task PublishAsync_UnmatchedEmail_LogsWarningWithEmailIdWithoutRawBody()
    {
        var handler = new RecordingHandler();
        var logger = new TestLogger<DefaultNotificationService>();
        using var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri(DefaultNotificationService.BaseUrl)
        };

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [Configuration.NotificationToken] = "token-123",
                [Configuration.NotificationDestination] = "user@example.com"
            })
            .Build();

        var service = new DefaultNotificationService(httpClient, new StubFormatter(null), configuration, logger);
        const string sensitiveBody = "Unmatched raw email content $999.99";

        var published = await service.PublishAsync([new Email("msg-42", sensitiveBody)]);

        Assert.Empty(published);
        Assert.Empty(handler.AccessTokenHeaders);
        var warning = Assert.Single(logger.Entries, e => e.Level == Microsoft.Extensions.Logging.LogLevel.Warning);
        Assert.Contains("msg-42", warning.Message);
        Assert.DoesNotContain(sensitiveBody, warning.Message);
    }

    [Fact]
    public async Task PublishAsync_HttpFailure_LogsStatusCodeAndSanitizedErrorBody()
    {
        const string token = "secret-push-token";
        var handler = new RecordingHandler(_ => new HttpResponseMessage(HttpStatusCode.Unauthorized)
        {
            ReasonPhrase = "Unauthorized",
            Content = new StringContent($"{{\"error\":\"bad token {token}\"}}\nline2")
        });
        var logger = new TestLogger<DefaultNotificationService>();
        using var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri(DefaultNotificationService.BaseUrl)
        };

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [Configuration.NotificationToken] = token,
                [Configuration.NotificationDestination] = "user@example.com"
            })
            .Build();

        var service = new DefaultNotificationService(
            httpClient,
            new StubFormatter(new AppLinkProperties("15.00", "Coffee Shop", "Chase")),
            configuration,
            logger);

        var published = await service.PublishAsync([new Email("msg-99", "body")]);

        Assert.Empty(published);
        var error = Assert.Single(logger.Entries, e => e.Level == Microsoft.Extensions.Logging.LogLevel.Error);
        Assert.Contains("msg-99", error.Message);
        Assert.Contains("401", error.Message);
        Assert.Contains("[REDACTED]", error.Message);
        Assert.DoesNotContain(token, error.Message);
        Assert.DoesNotContain("\n", error.Message);
    }

    [Fact]
    public void AddDefaultServices_RegistersSingleINotificationServiceDescriptor()
    {
        var services = new ServiceCollection()
            .ConfigureServices()
            .AddDefaultServices();

        var notificationDescriptors = services
            .Where(d => d.ServiceType == typeof(INotificationService))
            .ToArray();

        Assert.Single(notificationDescriptors);
        Assert.Equal(ServiceLifetime.Transient, notificationDescriptors[0].Lifetime);
    }
}
