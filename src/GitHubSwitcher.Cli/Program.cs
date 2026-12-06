using GitHubSwitcher.Cli;
using Microsoft.Extensions.DependencyInjection;

using var provider = CliServices.Build();
var application = provider.GetRequiredService<CliApplication>();

using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, eventArgs) =>
{
    eventArgs.Cancel = true;
    cancellation.Cancel();
};

return await application.RunAsync(args, cancellation.Token);