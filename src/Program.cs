using Almond;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

var services = new ServiceCollection()
        .ConfigureServices()
        .AddDefaultServices()
        .BuildServiceProvider();

var configuration = services.GetRequiredService<IConfiguration>();
var validation = ConfigurationValidator.Validate(configuration, ExecutionMode.Run);

if (!validation.IsValid)
{
    Console.Error.WriteLine("Configuration validation failed:");
    foreach (var error in validation.Errors)
        Console.Error.WriteLine($"  - {error}");

    return 1;
}

var application = services.GetRequiredService<AlmondAlerts>();

await application.ExecuteAsync();
return 0;