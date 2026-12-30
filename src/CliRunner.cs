using Almond.Contracts;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Almond;

internal static class CliRunner
{
    public static async Task<int> RunAsync(
        string[]? args,
        Func<ExecutionMode, IServiceProvider> serviceProviderFactory,
        TextWriter stdout,
        TextWriter stderr)
    {
        if (!CliOptions.TryParse(args, out var options, out var parseError))
        {
            await stderr.WriteLineAsync(parseError);
            await stderr.WriteLineAsync(CliOptions.UsageText);
            return 1;
        }

        if (options!.ShowHelp)
        {
            await stdout.WriteLineAsync(CliOptions.UsageText);
            return 0;
        }

        var services = serviceProviderFactory(options.Mode);
        try
        {
            var configuration = services.GetRequiredService<IConfiguration>();
            var validation = ConfigurationValidator.Validate(configuration, options.Mode);

            if (!validation.IsValid)
            {
                await stderr.WriteLineAsync("Configuration validation failed:");
                foreach (var error in validation.Errors)
                    await stderr.WriteLineAsync($"  - {error}");

                return 1;
            }

            switch (options.Mode)
            {
                case ExecutionMode.TestRegex:
                    return await RunTestRegexAsync(
                        options.SampleFilePath!,
                        services.GetRequiredService<INotificationFormatter>(),
                        stdout,
                        stderr);

                case ExecutionMode.DryRun:
                    await services.GetRequiredService<AlmondAlerts>().ExecuteDryRunAsync(stdout);
                    return 0;

                case ExecutionMode.Run:
                default:
                    await services.GetRequiredService<AlmondAlerts>().ExecuteAsync();
                    return 0;
            }
        }
        finally
        {
            if (services is IAsyncDisposable asyncDisposable)
                await asyncDisposable.DisposeAsync();
            else if (services is IDisposable disposable)
                disposable.Dispose();
        }
    }

    private static async Task<int> RunTestRegexAsync(
        string sampleFilePath,
        INotificationFormatter formatter,
        TextWriter stdout,
        TextWriter stderr)
    {
        if (!File.Exists(sampleFilePath))
        {
            await stderr.WriteLineAsync($"Sample email file not found: {sampleFilePath}");
            return 1;
        }

        var sampleBody = await File.ReadAllTextAsync(sampleFilePath);
        var properties = formatter.ExtractAppLinkProperties(sampleBody);

        if (properties is null)
        {
            await stderr.WriteLineAsync($"No transaction match found in '{sampleFilePath}'.");
            return 1;
        }

        var appLink = formatter.CreateAppLink(properties);
        await stdout.WriteLineAsync($"Amount: {properties.Amount}");
        await stdout.WriteLineAsync($"Title: {properties.Title}");
        await stdout.WriteLineAsync($"Account: {properties.Account}");
        await stdout.WriteLineAsync($"AppLink: {appLink}");
        return 0;
    }
}
