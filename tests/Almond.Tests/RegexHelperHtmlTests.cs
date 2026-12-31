namespace Almond.Tests;

public class RegexHelperHtmlTests
{
    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Almond.sln")))
            {
                return directory.FullName;
            }
            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate Almond.sln from test base directory.");
    }

    [Fact]
    public void StandaloneRegexHelper_ExistsAndIsSelfContainedOfflineHtml()
    {
        var repoRoot = FindRepositoryRoot();
        var helperPath = Path.Combine(repoRoot, "tools", "regex-helper.html");

        Assert.True(File.Exists(helperPath), $"Expected standalone helper at {helperPath}");

        var html = File.ReadAllText(helperPath);

        Assert.Contains("Content-Security-Policy", html);
        Assert.Contains("default-src 'none'", html);
        Assert.DoesNotContain("<script src=", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<link rel=\"stylesheet\"", html, StringComparison.OrdinalIgnoreCase);

        Assert.Contains(Configuration.EmailQuery, html);
        Assert.Contains(Configuration.AmountRegex, html);
        Assert.Contains(Configuration.TitleRegex, html);
        Assert.Contains(Configuration.AccountRegex, html);
        Assert.Contains(Configuration.AccountMap, html);
        Assert.Contains(Configuration.CashewEndpoint, html);
        Assert.Contains(Configuration.CurrencySymbol, html);
        Assert.Contains(Configuration.NotificationTitleTemplate, html);
        Assert.Contains(Configuration.NotificationBodyTemplate, html);

        Assert.Contains("https://cashewapp.web.app/", html);
        Assert.Contains($"value=\"{Configuration.DefaultCashewEndpoint}\"", html);
        Assert.Contains($"value=\"{Configuration.ReviewCashewEndpoint}\"", html);
        Assert.Contains($"currencySymbol: \"{Configuration.DefaultCurrencySymbol}\"", html);
        Assert.Contains(Configuration.DefaultTitleTemplate, html);
        Assert.Contains(Configuration.DefaultBodyTemplate, html);
    }

    [Fact]
    public void Readme_LinksToStandaloneRegexHelper()
    {
        var repoRoot = FindRepositoryRoot();
        var readmePath = Path.Combine(repoRoot, "README.md");
        var readme = File.ReadAllText(readmePath);

        Assert.Contains("tools/regex-helper.html", readme);
    }
}