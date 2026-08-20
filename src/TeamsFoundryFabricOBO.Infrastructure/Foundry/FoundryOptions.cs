namespace TeamsFoundryFabricOBO.Infrastructure.Foundry;

public sealed class FoundryOptions
{
    public const string SectionName = "Foundry";

    public required string ProjectEndpoint { get; init; }

    public required string AgentName { get; init; }

    public string AgentVersion { get; init; } = string.Empty;

    public int RunTimeoutSeconds { get; init; } = 90;

    public int MaxFunctionRounds { get; init; } = 6;

    public int MaxCallsPerRound { get; init; } = 4;

    public int MaxTotalCalls { get; init; } = 8;

    public void Validate(bool requireAgentVersion = false)
    {
        if (!Uri.TryCreate(ProjectEndpoint, UriKind.Absolute, out Uri? endpoint) ||
            endpoint.Scheme != Uri.UriSchemeHttps)
        {
            throw new InvalidOperationException("Foundry:ProjectEndpoint must be an absolute HTTPS URI.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(AgentName);
        if (requireAgentVersion && string.IsNullOrWhiteSpace(AgentVersion))
        {
            throw new InvalidOperationException(
                "Foundry:AgentVersion is required outside Development.");
        }

        if (RunTimeoutSeconds is < 10 or > 300)
        {
            throw new InvalidOperationException("Foundry:RunTimeoutSeconds must be between 10 and 300.");
        }

        if (MaxFunctionRounds is < 1 or > 10)
        {
            throw new InvalidOperationException("Foundry:MaxFunctionRounds must be between 1 and 10.");
        }

        if (MaxCallsPerRound is < 1 or > 8)
        {
            throw new InvalidOperationException("Foundry:MaxCallsPerRound must be between 1 and 8.");
        }

        if (MaxTotalCalls < MaxCallsPerRound || MaxTotalCalls > 20)
        {
            throw new InvalidOperationException(
                "Foundry:MaxTotalCalls must be at least MaxCallsPerRound and no greater than 20.");
        }
    }
}
