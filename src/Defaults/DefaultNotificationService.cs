using Almond.Contracts;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Almond;

internal partial class DefaultNotificationService(HttpClient httpClient,
                                          INotificationFormatter formatter,
                                          IConfiguration configuration,
                                          ILogger<DefaultNotificationService> logger) : INotificationService
{
    private const string PushUrl = "/v2/pushes";
    private JsonSerializerOptions _serializeOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
    };

    public const string BaseUrl = "https://api.pushbullet.com";

    public async ValueTask<IEnumerable<Email>> PublishAsync(Email[] emails)
    {
        if (emails is null || emails.Length == 0) return [];

        var accessToken = configuration[Configuration.NotificationToken];

        if (string.IsNullOrWhiteSpace(accessToken)) return [];

        var tasks = emails.Select(email => PublishNotificationAsync(email, accessToken));
        var results = await Task.WhenAll(tasks);

        return results.Where(r => r is not null)
                      .Select(x => x!)
                      .ToArray();
    }

    private async Task<Email?> PublishNotificationAsync(Email email, string accessToken)
    {
        try
        {
            var properties = formatter.ExtractAppLinkProperties(email.Body);

            if (properties is null)
            {
                logger.LogWarning("Skipping email {EmailId}: transaction properties could not be extracted", email.Id);
                return null;
            }

            var notification = CreateNotification(properties);
            var success = await SendNotificationAsync(email.Id, notification, accessToken);

            return success ? email : null;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to publish notification for email: {EmailId}", email.Id);

            return null;
        }
    }

    private Notification CreateNotification(AppLinkProperties properties) => new(
        "link",
        Render(configuration.GetOrDefault(Configuration.NotificationTitleTemplate, Configuration.DefaultTitleTemplate), properties),
        Render(configuration.GetOrDefault(Configuration.NotificationBodyTemplate, Configuration.DefaultBodyTemplate), properties),
        formatter.CreateAppLink(properties),
        configuration[Configuration.NotificationDestination]!
    );

    [GeneratedRegex(@"\{(currency|amount|title|account)\}")]
    private static partial Regex Placeholder();

    // Single pass: placeholder-like text inside a merchant name is never expanded.
    private string Render(string template, AppLinkProperties properties) =>
        Placeholder().Replace(template, match => match.Groups[1].Value switch
        {
            "currency" => configuration.GetOrDefault(Configuration.CurrencySymbol, Configuration.DefaultCurrencySymbol),
            "amount" => properties.Amount,
            "title" => properties.Title,
            _ => properties.Account
        });

    private async Task<bool> SendNotificationAsync(string emailId, Notification notification, string accessToken)
    {
        var json = JsonSerializer.Serialize(notification, _serializeOptions);
        using var request = new HttpRequestMessage(HttpMethod.Post, PushUrl)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
        request.Headers.Add("Access-Token", accessToken);

        using var response = await httpClient.SendAsync(request);

        if (!response.IsSuccessStatusCode)
        {
            var errorBody = await response.Content.ReadAsStringAsync();
            logger.LogError(
                "Pushbullet request failed for email {EmailId} with status {StatusCode} ({ReasonPhrase}): {ErrorBody}",
                emailId,
                (int)response.StatusCode,
                response.ReasonPhrase,
                SanitizeErrorBody(errorBody, accessToken));
            return false;
        }

        return true;
    }

    private static string SanitizeErrorBody(string body, string accessToken)
    {
        if (string.IsNullOrWhiteSpace(body))
            return "(empty)";

        var sanitized = !string.IsNullOrEmpty(accessToken)
            ? body.Replace(accessToken, "[REDACTED]", StringComparison.Ordinal)
            : body;

        sanitized = sanitized.ReplaceLineEndings(" ").Trim();

        const int maxLength = 500;
        return sanitized.Length > maxLength
            ? string.Concat(sanitized.AsSpan(0, maxLength), "...")
            : sanitized;
    }
}