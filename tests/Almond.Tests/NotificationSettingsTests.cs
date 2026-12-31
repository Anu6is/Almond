using Almond.Contracts;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace Almond.Tests;

public class NotificationSettingsTests
{
    [Theory]
    [InlineData(null, "addTransaction")]
    [InlineData("", "addTransaction")]
    [InlineData("/addTransactionRoute", "addTransactionRoute")]
    public void CreateAppLink_UsesConfiguredEndpoint(string? setting, string expected)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [Configuration.CashewEndpoint] = setting })
            .Build();
        INotificationFormatter formatter = new CashewFormatter(configuration, NullLogger<CashewFormatter>.Instance);

        var url = formatter.CreateAppLink(new AppLinkProperties("1.00", "Shop", "Chase"));

        Assert.Equal($"https://cashewapp.web.app/{expected}?amount=-1.00&title=Shop&account=Chase", url);
    }
}