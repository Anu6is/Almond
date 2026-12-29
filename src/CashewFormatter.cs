using Almond.Contracts;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Almond;

internal sealed class CashewFormatter : INotificationFormatter
{
    private readonly Regex _infoExtractor;
    private readonly Dictionary<string, string> _accounts;

    public CashewFormatter(IConfiguration configuration, ILogger<CashewFormatter> logger)
    {
        _infoExtractor = new Regex(
            configuration[Configuration.AmountRegex] +
            configuration[Configuration.TitleRegex] +
            configuration[Configuration.AccountRegex],
            RegexOptions.Compiled |
            RegexOptions.Singleline);

        var accountMapJson = configuration[Configuration.AccountMap];
        _accounts = !string.IsNullOrWhiteSpace(accountMapJson)
            ? JsonSerializer.Deserialize<Dictionary<string, string>>(accountMapJson)
              ?? throw new InvalidOperationException($"{Configuration.AccountMap} deserialized to null.")
            : [];

        if (_accounts.Count == 0)
            logger.LogInformation("No account mappings configured");
    }

    public AppLinkProperties? ExtractAppLinkProperties(string text)
    {
        Match match = _infoExtractor.Match(text);

        if (match.Success)
        {
            var account = match.Groups[3].Value;

            account = _accounts.TryGetValue(account, out var accountName) ? accountName : account;

            return new AppLinkProperties(match.Groups[1].Value, match.Groups[2].Value, account);
        }

        return null;
    }
}
