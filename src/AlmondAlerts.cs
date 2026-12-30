using Almond.Contracts;
using Microsoft.Extensions.Logging;

namespace Almond;

internal sealed class AlmondAlerts(
    IEmailService emailService,
    INotificationService notificationService,
    INotificationFormatter formatter,
    ILogger<AlmondAlerts> logger)
{
    internal async ValueTask ExecuteAsync()
    {
        if (!await emailService.InitializeAsync()) return;

        var emails = await emailService.FetchEmailsAsync();

        logger.LogInformation("Retrieved {count} alert(s)", emails.Length);

        if (emails.Length == 0) return;

        var published = await notificationService.PublishAsync(emails);

        logger.LogInformation("Published {count} alert(s)", published.Count());

        foreach (var email in published)
            await emailService.MarkAsReadAsync(email.Id);

        return;
    }

    internal async ValueTask ExecuteDryRunAsync(TextWriter output)
    {
        if (!await emailService.InitializeAsync()) return;

        var emails = await emailService.FetchEmailsAsync();

        logger.LogInformation("Retrieved {count} alert(s) (dry run)", emails.Length);

        if (emails.Length == 0) return;

        var matchedCount = 0;

        foreach (var email in emails)
        {
            var properties = formatter.ExtractAppLinkProperties(email.Body);
            if (properties is null)
            {
                logger.LogWarning("Skipping email {EmailId}: transaction properties could not be extracted", email.Id);
                continue;
            }

            matchedCount++;
            var appLink = formatter.CreateAppLink(properties);
            await output.WriteLineAsync($"[{email.Id}] {appLink}");
        }

        logger.LogInformation(
            "Dry run matched {MatchedCount} of {TotalCount} alert(s); notifications and email state changes were skipped",
            matchedCount,
            emails.Length);
    }
}
