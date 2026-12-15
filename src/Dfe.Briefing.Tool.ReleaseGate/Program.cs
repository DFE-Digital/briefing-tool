using Dfe.Briefing.Tool.Infrastructure;
using Dfe.Briefing.Tool.Infrastructure.Constants;
using Dfe.Briefing.Tool.Infrastructure.Extensions;
using Dfe.Briefing.Tool.ReleaseGate.Constants;
using Dfe.Briefing.Tool.ReleaseGate.Extensions;
using GovUK.Dfe.AI.Agents.Evaluation.QualityGate;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

var command = args.FirstOrDefault() ?? CommandNames.Gate;

if (command != CommandNames.Gate)
{
    await Console.Error.WriteLineAsync($"""
        Usage:
          {CommandNames.Gate}   Run the rubric quality gate on every test case (exit 1 if the release is blocked)
        """);
    return QualityGateConsole.CouldNotRun;
}

var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
{
    ContentRootPath = AppContext.BaseDirectory,
    DisableDefaults = true
});

// The settings shared with the web app first, then the gate's own; secrets come from user secrets locally, or
// environment variables in a pipeline (e.g. AiAgents__Authentication__ClientSecret).
builder.Configuration
    .AddSharedSettings()
    .AddJsonFile(Settings.AppSettingsFile, optional: false)
    .AddUserSecrets(typeof(Program).Assembly, optional: true)
    .AddEnvironmentVariables();

// Turn off the web app's shared run slots for the gate. Both lines are needed: the web app and the gate share user
// secrets, and a MaxRunsAcrossInstances left there turns the slots on, which then requires the container URI.
builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
{
    [Settings.GlobalConcurrencyRunsKey] = null,
    [Settings.GlobalConcurrencyContainerKey] = null
});

// The agents as the web app runs them, and the rubric quality gate that tests them (TestCases, appsettings.json).
builder.Services.AddInfrastructure(builder.Configuration, agents => agents.AddRubricQualityGate());

// Same cloud_RoleName as the web app; its own cloud_RoleInstance tells the gate's telemetry apart.
var telemetryOn = builder.AddApplicationInsights(Telemetry.RoleInstance);

using var host = builder.Build();
var services = host.Services;
if (telemetryOn)
    services.StartTelemetry();
else
    Console.WriteLine($"{TelemetrySettings.ConnectionStringKey} isn't set, so results aren't sent to Application Insights.");

using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; cancellation.Cancel(); };

try
{
    // The library runs the gate, writes each agent's outcome and why, logs anything that stops it, and returns the
    // exit code: 0 to release (a pass or a warning), 1 when it fails, 2 when it couldn't run or was cancelled.
    return await QualityGateConsole.RunAsync(services, cancellation.Token);
}
finally
{
    if (telemetryOn)
        services.FlushTelemetry();
}
