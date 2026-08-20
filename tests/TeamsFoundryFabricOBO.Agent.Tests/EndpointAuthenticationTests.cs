using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace TeamsFoundryFabricOBO.Agent.Tests;

[Collection("Environment variables")]
public sealed class EndpointAuthenticationTests
{
    [Fact]
    public async Task MessagesEndpointRequiresAuthenticationInDevelopment()
    {
        Dictionary<string, string?> originals = SetTestEnvironment();

        try
        {
            await using var factory = new WebApplicationFactory<Program>();
            using HttpClient client = factory.CreateClient(
                new WebApplicationFactoryClientOptions
                {
                    AllowAutoRedirect = false
                });

            using HttpResponseMessage response = await client.PostAsJsonAsync(
                "/api/messages",
                new
                {
                    type = "message",
                    id = "activity-1",
                    text = "show sales"
                },
                CancellationToken.None);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
        finally
        {
            RestoreEnvironment(originals);
        }
    }

    [Fact]
    public async Task MalformedBearerTokenReturnsUnauthorized()
    {
        Dictionary<string, string?> originals = SetTestEnvironment();

        try
        {
            await using var factory = new WebApplicationFactory<Program>();
            using HttpClient client = factory.CreateClient();
            client.DefaultRequestHeaders.Authorization =
                new("Bearer", "not-a-jwt");

            using HttpResponseMessage response = await client.PostAsJsonAsync(
                "/api/messages",
                new { type = "message", id = "activity-2", text = "show sales" },
                CancellationToken.None);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
        finally
        {
            RestoreEnvironment(originals);
        }
    }

    private static Dictionary<string, string?> SetTestEnvironment()
    {
        var values = new Dictionary<string, string?>
        {
            ["TokenValidation__Audiences__0"] =
                "11111111-1111-1111-1111-111111111111",
            ["Foundry__ProjectEndpoint"] =
                "https://example.services.ai.azure.com/api/projects/sample",
            ["Foundry__AgentName"] = "sample",
            ["FabricSql__Server"] =
                "sample.datawarehouse.fabric.microsoft.com",
            ["FabricSql__Database"] = "SampleWarehouse"
        };
        Dictionary<string, string?> originals = values.Keys.ToDictionary(
            key => key,
            Environment.GetEnvironmentVariable);

        foreach ((string key, string? value) in values)
        {
            Environment.SetEnvironmentVariable(key, value);
        }

        return originals;
    }

    private static void RestoreEnvironment(
        IReadOnlyDictionary<string, string?> originals)
    {
        foreach ((string key, string? value) in originals)
        {
            Environment.SetEnvironmentVariable(key, value);
        }
    }
}

[CollectionDefinition("Environment variables", DisableParallelization = true)]
public sealed class EnvironmentVariableCollection;
