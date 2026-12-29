using Almond.Contracts;

namespace Almond.Tests;

public class NotificationFormatterTests
{
    private sealed class StubNotificationFormatter : INotificationFormatter
    {
        public AppLinkProperties? ExtractAppLinkProperties(string text) => null;
    }

    [Fact]
    public void CreateAppLink_StandardProperties_ReturnsExpectedCashewUrl()
    {
        INotificationFormatter formatter = new StubNotificationFormatter();
        var properties = new AppLinkProperties("42.50", "Bakery", "Chase");

        var url = formatter.CreateAppLink(properties);

        Assert.Equal("https://cashewapp.web.app/addTransaction?amount=-42.50&title=Bakery&account=Chase", url);
    }

    [Fact]
    public void CreateAppLink_SpecialCharactersInTitleAndAccount_UrlEscapesValues()
    {
        INotificationFormatter formatter = new StubNotificationFormatter();
        var properties = new AppLinkProperties("12.99", "AT&T #1 Store? Yes/No", "Chase & Co.");

        var url = formatter.CreateAppLink(properties);

        Assert.Equal(
            "https://cashewapp.web.app/addTransaction?amount=-12.99&title=AT%26T%20%231%20Store%3F%20Yes%2FNo&account=Chase%20%26%20Co.",
            url);
    }
}
