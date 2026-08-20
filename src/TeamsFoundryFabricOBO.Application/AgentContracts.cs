namespace TeamsFoundryFabricOBO.Application;

public sealed record AgentRequest(
    string Prompt,
    string CorrelationId,
    DelegatedUserSqlContext DelegatedUser);

public sealed record AgentReply(string Text, string? ResponseId);

public interface IFoundryAgentService
{
    Task<AgentReply> RunAsync(AgentRequest request, CancellationToken cancellationToken);
}
