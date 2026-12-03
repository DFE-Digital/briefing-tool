using Dfe.Briefing.Tool.Infrastructure;
using Dfe.Briefing.Tool.Infrastructure.Exceptions;
using Dfe.Briefing.Tool.Infrastructure.Extensions;
using Dfe.Briefing.Tool.Web.Constants;
using Dfe.Briefing.Tool.Web.Services;
using GovUk.Frontend.AspNetCore;
using System.Diagnostics.CodeAnalysis;

namespace Dfe.Briefing.Tool.Web.Extensions;

[ExcludeFromCodeCoverage]
public static class InfrastructureExtension
{
    private const string RequireTelemetryKey = "AiAgents:RequireTokenUsageTelemetry";
    private const string RequireGuardrailsKey = "AiAgents:RequireGuardrails";
    private const string GuardrailsSubscriptionIdKey = "AiAgents:Guardrails:SubscriptionId";

    /// <exception cref="AgentConfigurationException">Application Insights isn't set, and telemetry is required; or the
    /// guardrails aren't set, and they're required.</exception>
    public static WebApplicationBuilder AddInfrastructure(this WebApplicationBuilder builder)
    {
        // Without its settings the guardrails are left out, so the app would run with nothing screening prompts or
        // evidence: stop it starting instead, unless they're turned off on purpose for local development.
        if (builder.Configuration.GetValue(RequireGuardrailsKey, defaultValue: true)
            && string.IsNullOrWhiteSpace(builder.Configuration[GuardrailsSubscriptionIdKey]))
            throw new AgentConfigurationException(ErrorMessages.GuardrailsMissing);

        // Every page's errors are shown by the one error summary in the layout (_ErrorSummary), not one the tag helpers add.
        builder.Services.AddGovUkFrontend(options => options.ErrorSummaryGeneration = ErrorSummaryGenerationOptions.None);
        builder.Services.AddInfrastructure(builder.Configuration); 
        builder.AddSecurityServices();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<IAnalyticsConsentService, AnalyticsConsentService>();
        if (builder.AddApplicationInsights())
            builder.AddWebTelemetry();
        else if (builder.Configuration.GetValue(RequireTelemetryKey, defaultValue: true))
            throw new AgentConfigurationException(ErrorMessages.ApplicationInsightsMissing);
        builder.Services.AddHealthChecks();
        builder.Services.AddRazorPages(options =>
        {
            options.Conventions.AuthorizeFolder("/");

            options.Conventions.AllowAnonymousToFolder("/Public");
            options.Conventions.AllowAnonymousToFolder("/Errors");
        }); 

        return builder;
    } 
}
