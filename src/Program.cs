using Almond;
using Microsoft.Extensions.DependencyInjection;

return await CliRunner.RunAsync(
    args,
    mode =>
    {
        var services = new ServiceCollection().ConfigureServices();
        if (mode != ExecutionMode.TestRegex)
            services.AddDefaultServices();

        return services.BuildServiceProvider();
    },
    Console.Out,
    Console.Error);
