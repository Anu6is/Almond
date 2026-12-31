namespace Almond.Contracts;

public interface INotificationFormatter
{
    /// <summary>
    /// Gets the properties required for creating an add transaction app link from the text provided
    /// </summary>
    /// <param name="text">The text from which the properties should be extracted</param>
    /// <returns><see cref="AppLinkProperties"/></returns>
    AppLinkProperties? ExtractAppLinkProperties(string text);


    public string CreateAppLink(AppLinkProperties properties) => BuildAppLink("addTransaction", properties);

    protected static string BuildAppLink(string endpoint, AppLinkProperties properties) =>
        $"https://cashewapp.web.app/{endpoint}?amount=-{properties.Amount}" +
        $"&title={Uri.EscapeDataString(properties.Title)}" +
        $"&account={Uri.EscapeDataString(properties.Account)}";
}