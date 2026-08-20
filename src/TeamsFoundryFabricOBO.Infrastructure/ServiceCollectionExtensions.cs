using Azure.AI.Projects;
using Azure.Core;
using Azure.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using TeamsFoundryFabricOBO.Application;
using TeamsFoundryFabricOBO.Infrastructure.Fabric;
using TeamsFoundryFabricOBO.Infrastructure.Foundry;

namespace TeamsFoundryFabricOBO.Infrastructure;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddTeamsFoundryFabricInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        bool isDevelopment)
    {
        services.AddOptions<FoundryOptions>()
            .Bind(configuration.GetSection(FoundryOptions.SectionName))
            .Validate(
                options => IsValid(options, requireAgentVersion: !isDevelopment),
                "Foundry configuration is invalid.")
            .ValidateOnStart();
        services.AddOptions<FabricSqlOptions>()
            .Bind(configuration.GetSection(FabricSqlOptions.SectionName))
            .Validate(IsValid, "Fabric SQL configuration is invalid.")
            .ValidateOnStart();

        services.AddSingleton(sp =>
        {
            FoundryOptions options = sp.GetRequiredService<IOptions<FoundryOptions>>().Value;
            options.Validate(requireAgentVersion: !isDevelopment);

            TokenCredential credential = isDevelopment
                ? new DefaultAzureCredential()
                : CreateManagedIdentityCredential(configuration);

            return new AIProjectClient(
                new Uri(options.ProjectEndpoint),
                credential,
                new AIProjectClientOptions
                {
                    NetworkTimeout = TimeSpan.FromSeconds(45),
                    EnableDistributedTracing = true,
                    UserAgentApplicationId = "teams-foundry-fabric-obo"
                });
        });

        services.AddSingleton<IFoundryResponseSessionFactory, AzureFoundryResponseSessionFactory>();
        services.AddSingleton<IFoundryAgentService, FoundryAgentService>();
        services.AddSingleton<IFabricSqlConnectionFactory, FabricSqlConnectionFactory>();
        services.AddSingleton<IFabricSqlExecutor, FabricSqlExecutor>();
        services.AddSingleton<IFabricQueryService, FabricQueryService>();
        services.AddSingleton<IAgentFunctionDispatcher, AgentFunctionDispatcher>();

        return services;
    }

    private static ManagedIdentityCredential CreateManagedIdentityCredential(
        IConfiguration configuration)
    {
        string? clientId = configuration["AZURE_CLIENT_ID"];
        return string.IsNullOrWhiteSpace(clientId)
            ? new ManagedIdentityCredential(ManagedIdentityId.SystemAssigned)
            : new ManagedIdentityCredential(
                ManagedIdentityId.FromUserAssignedClientId(clientId));
    }

    private static bool IsValid(FoundryOptions options, bool requireAgentVersion)
    {
        try
        {
            options.Validate(requireAgentVersion);
            return true;
        }
        catch (Exception exception)
            when (exception is ArgumentException or InvalidOperationException)
        {
            return false;
        }
    }

    private static bool IsValid(FabricSqlOptions options)
    {
        try
        {
            options.Validate();
            return true;
        }
        catch (Exception exception)
            when (exception is ArgumentException or InvalidOperationException)
        {
            return false;
        }
    }
}
