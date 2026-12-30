namespace Almond;

internal sealed record CliOptions(ExecutionMode Mode, string? SampleFilePath = null, bool ShowHelp = false)
{
    public static string UsageText =>
        """
        Usage:
          Almond                     Run Gmail fetch, Cashew AppLink extraction, notification delivery, and mark-as-read.
          Almond --dry-run           Run Gmail fetch and regex extraction, printing Cashew AppLinks without sending notifications or modifying emails.
          Almond --test-regex <file> Test regex extraction, ACCOUNT_MAP lookup, and Cashew AppLink formatting against a local sample email file.
          Almond --help              Show this help message.
        """;

    public static bool TryParse(string[]? args, out CliOptions? options, out string? errorMessage)
    {
        options = null;
        errorMessage = null;

        if (args is null || args.Length == 0)
        {
            options = new CliOptions(ExecutionMode.Run);
            return true;
        }

        if (args.Length == 1 && args[0] is "--help" or "-h")
        {
            options = new CliOptions(ExecutionMode.Run, ShowHelp: true);
            return true;
        }

        if (args.Contains("--dry-run") &&
            args.Any(arg => arg == "--test-regex" || arg.StartsWith("--test-regex=", StringComparison.Ordinal)))
        {
            errorMessage = "Options '--dry-run' and '--test-regex' cannot be combined.";
            return false;
        }

        if (args.Length == 1 && args[0] == "--dry-run")
        {
            options = new CliOptions(ExecutionMode.DryRun);
            return true;
        }

        if (args[0] == "--test-regex")
        {
            if (args.Length < 2 || string.IsNullOrWhiteSpace(args[1]) || args[1].StartsWith("--", StringComparison.Ordinal))
            {
                errorMessage = "Missing required file path for '--test-regex <file>'.";
                return false;
            }

            if (args.Length > 2)
            {
                errorMessage = $"Unexpected extra argument '{args[2]}'.";
                return false;
            }

            options = new CliOptions(ExecutionMode.TestRegex, SampleFilePath: args[1]);
            return true;
        }

        if (args.Length == 1 && args[0].StartsWith("--test-regex=", StringComparison.Ordinal))
        {
            var filePath = args[0]["--test-regex=".Length..];
            if (string.IsNullOrWhiteSpace(filePath))
            {
                errorMessage = "Missing required file path for '--test-regex=<file>'.";
                return false;
            }

            options = new CliOptions(ExecutionMode.TestRegex, SampleFilePath: filePath);
            return true;
        }

        errorMessage = $"Unknown or unsupported CLI arguments: '{string.Join(' ', args)}'.";
        return false;
    }
}
