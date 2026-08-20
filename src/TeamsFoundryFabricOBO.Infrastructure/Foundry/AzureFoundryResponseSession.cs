using System.ClientModel;
using Azure.AI.Extensions.OpenAI;
using Azure.AI.Projects;
using Azure.AI.Projects.Agents;
using Microsoft.Extensions.Options;
using OpenAI.Responses;

namespace TeamsFoundryFabricOBO.Infrastructure.Foundry;

public sealed class AzureFoundryResponseSessionFactory(
    AIProjectClient projectClient,
    IOptions<FoundryOptions> options) : IFoundryResponseSessionFactory
{
    private readonly SemaphoreSlim _versionLock = new(1, 1);
    private string? _resolvedVersion;

    public async Task<IFoundryResponseSession> CreateAsync(
        CancellationToken cancellationToken)
    {
        FoundryOptions value = options.Value;
        string version = string.IsNullOrWhiteSpace(value.AgentVersion)
            ? await ResolveLatestVersionAsync(value.AgentName, cancellationToken).ConfigureAwait(false)
            : value.AgentVersion;

        var reference = new AgentReference(value.AgentName, version);
        ProjectResponsesClient responses =
            projectClient.ProjectOpenAIClient.GetProjectResponsesClientForAgent(reference);

        return new AzureFoundryResponseSession(responses);
    }

    private async Task<string> ResolveLatestVersionAsync(
        string agentName,
        CancellationToken cancellationToken)
    {
        if (_resolvedVersion is not null)
        {
            return _resolvedVersion;
        }

        await _versionLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_resolvedVersion is not null)
            {
                return _resolvedVersion;
            }

            ClientResult<ProjectsAgentRecord> result =
                await projectClient.AgentAdministrationClient.GetAgentAsync(
                    agentName,
                    cancellationToken).ConfigureAwait(false);
            ProjectsAgentVersion? latest = result.Value.GetLatestVersion();
            _resolvedVersion = latest?.Version
                ?? throw new InvalidOperationException(
                    $"Foundry agent '{agentName}' has no published version.");
            return _resolvedVersion;
        }
        finally
        {
            _versionLock.Release();
        }
    }
}

internal sealed class AzureFoundryResponseSession(ProjectResponsesClient responses)
    : IFoundryResponseSession
{
    public async Task<FoundryTurn> SendUserMessageAsync(
        string prompt,
        CancellationToken cancellationToken)
    {
        var options = new CreateResponseOptions();
        options.InputItems.Add(ResponseItem.CreateUserMessageItem(prompt));
        return await SendAsync(options, cancellationToken).ConfigureAwait(false);
    }

    public async Task<FoundryTurn> SendFunctionOutputsAsync(
        string previousResponseId,
        IReadOnlyList<FoundryFunctionOutput> outputs,
        CancellationToken cancellationToken)
    {
        var options = new CreateResponseOptions
        {
            PreviousResponseId = previousResponseId
        };

        foreach (FoundryFunctionOutput output in outputs)
        {
            options.InputItems.Add(
                ResponseItem.CreateFunctionCallOutputItem(output.CallId, output.OutputJson));
        }

        return await SendAsync(options, cancellationToken).ConfigureAwait(false);
    }

    private async Task<FoundryTurn> SendAsync(
        CreateResponseOptions options,
        CancellationToken cancellationToken)
    {
        ClientResult<ResponseResult> result =
            await responses.CreateResponseAsync(options, cancellationToken).ConfigureAwait(false);

        ResponseResult response = result.Value;
        FoundryFunctionCall[] calls = response.OutputItems
            .OfType<FunctionCallResponseItem>()
            .Select(item => new FoundryFunctionCall(
                item.CallId,
                item.FunctionName,
                item.FunctionArguments.ToString()))
            .ToArray();

        return new FoundryTurn(
            response.Id,
            response.GetOutputText() ?? string.Empty,
            calls);
    }
}
