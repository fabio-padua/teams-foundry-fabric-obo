using System.ClientModel;
using Azure.AI.Projects;
using Azure.AI.Projects.Agents;
using Azure.Identity;
using OpenAI.Responses;
using TeamsFoundryFabricOBO.Application;

string projectEndpoint = RequiredEnvironment("FOUNDRY_PROJECT_ENDPOINT");
string modelDeployment = RequiredEnvironment("FOUNDRY_MODEL_DEPLOYMENT");
string agentName =
    Environment.GetEnvironmentVariable("FOUNDRY_AGENT_NAME")
    ?? "teams-fabric-sales-agent";

var project = new AIProjectClient(
    new Uri(projectEndpoint),
    new DefaultAzureCredential());

var definition = ProjectsAgentDefinition.CreatePromptAgentDefinition(modelDeployment);
definition.Instructions = """
    You are a read-only sales analytics assistant in Microsoft Teams.

    Use the supplied functions whenever the user asks for facts from Fabric.
    Never invent metrics, rows, identities, permissions, or query results.
    The application enforces the signed-in user's Fabric permissions, RLS, and CLS.
    If a function reports an authorization or execution error, explain that the
    request could not be completed without exposing implementation details.
    Keep answers concise and mention the applied date range and region filters.
    Never ask for access tokens, credentials, SQL text, table names, or secrets.
    """;
definition.Tools.Add(CreateSalesSummaryTool());
definition.Tools.Add(CreateTopProductsTool());

var creation = new ProjectsAgentVersionCreationOptions(definition)
{
    Description = "Teams sales assistant using custom functions and delegated Fabric SQL access."
};
creation.Metadata["sample"] = "teams-foundry-fabric-obo";
creation.Metadata["schemaVersion"] = "1";

ClientResult<ProjectsAgentVersion> result =
    await project.AgentAdministrationClient.CreateAgentVersionAsync(
        agentName,
        creation,
        foundryFeatures: null,
        cancellationToken: CancellationToken.None);

Console.WriteLine($"FOUNDRY_AGENT_NAME={agentName}");
Console.WriteLine($"FOUNDRY_AGENT_VERSION={result.Value.Version}");

static FunctionTool CreateSalesSummaryTool() =>
    ResponseTool.CreateFunctionTool(
        functionName: FunctionNames.GetSalesSummary,
        functionDescription: """
        Returns sales totals grouped by region for an approved date range and optional exact region.
        """,
        functionParameters: BinaryData.FromString("""
        {
          "type": "object",
          "properties": {
            "startDate": {
              "type": "string",
              "format": "date",
              "description": "Inclusive start date in YYYY-MM-DD format."
            },
            "endDate": {
              "type": "string",
              "format": "date",
              "description": "Inclusive end date in YYYY-MM-DD format."
            },
            "region": {
              "type": ["string", "null"],
              "description": "Optional exact region name."
            }
          },
          "required": ["startDate", "endDate", "region"],
          "additionalProperties": false
        }
        """),
        strictModeEnabled: true);

static FunctionTool CreateTopProductsTool() =>
    ResponseTool.CreateFunctionTool(
        functionName: FunctionNames.GetTopProducts,
        functionDescription: """
        Returns the highest-revenue products for an approved date range and optional exact region.
        """,
        functionParameters: BinaryData.FromString("""
        {
          "type": "object",
          "properties": {
            "startDate": {
              "type": "string",
              "format": "date",
              "description": "Inclusive start date in YYYY-MM-DD format."
            },
            "endDate": {
              "type": "string",
              "format": "date",
              "description": "Inclusive end date in YYYY-MM-DD format."
            },
            "region": {
              "type": ["string", "null"],
              "description": "Optional exact region name."
            },
            "limit": {
              "type": "integer",
              "minimum": 1,
              "maximum": 20,
              "description": "Maximum number of products to return."
            }
          },
          "required": ["startDate", "endDate", "region", "limit"],
          "additionalProperties": false
        }
        """),
        strictModeEnabled: true);

static string RequiredEnvironment(string name) =>
    Environment.GetEnvironmentVariable(name) is { Length: > 0 } value
        ? value
        : throw new InvalidOperationException($"{name} is required.");
