using Azure.Monitor.OpenTelemetry.AspNetCore;
using Microsoft.Agents.Hosting.AspNetCore;
using Microsoft.Agents.Storage;
using OpenTelemetry;
using TeamsFoundryFabricOBO.Agent;
using TeamsFoundryFabricOBO.Infrastructure;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.AddAgentDefaults()
    .AddAgent<TeamsFabricAgent>()
    .AddAgentAuthorization(authorization =>
        authorization.AddBotConnectorAuthentication(),
        forceEnable: true);

builder.Services.AddSingleton<IStorage, MemoryStorage>();
builder.Services.AddTeamsFoundryFabricInfrastructure(
    builder.Configuration,
    builder.Environment.IsDevelopment());

if (!string.IsNullOrWhiteSpace(
        builder.Configuration["APPLICATIONINSIGHTS_CONNECTION_STRING"]))
{
    builder.Services.AddOpenTelemetry().UseAzureMonitor();
}

WebApplication app = builder.Build();

app.UseAgents();
app.MapDefaultAgentEndpoints();
app.MapGet("/healthz", () => Results.Ok(new { status = "healthy" }));

app.Run();

public partial class Program;
