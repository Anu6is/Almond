using System.Net;
using Almond.Contracts;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Almond.Tests;

public class DefaultNotificationServiceTests
{
    private sealed class RecordingHandler : HttpMessageHandler
    {
        public List<string[]> AccessTokenHeaders { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var values = request.Headers.TryGetValues("Access-Token", out var headerValues)
                ? headerValues.ToArray()
                : [];
            AccessTokenHeaders.Add(values);

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }
    }

    private sealed class StubFormatter : INotificationFormatter
    {
        public AppLinkProperties? ExtractAppLinkProperties(string text) => new("15.00", "Coffee Shop", "Chase");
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
            new StubFormatter(),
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
