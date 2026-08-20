namespace TeamsFoundryFabricOBO.Infrastructure.Foundry;

public sealed record FoundryFunctionCall(string CallId, string Name, string ArgumentsJson);

public sealed record FoundryFunctionOutput(string CallId, string OutputJson);

public sealed record FoundryTurn(
    string ResponseId,
    string Text,
    IReadOnlyList<FoundryFunctionCall> FunctionCalls);

public interface IFoundryResponseSession
{
    Task<FoundryTurn> SendUserMessageAsync(
        string prompt,
        CancellationToken cancellationToken);

    Task<FoundryTurn> SendFunctionOutputsAsync(
        string previousResponseId,
        IReadOnlyList<FoundryFunctionOutput> outputs,
        CancellationToken cancellationToken);
}

public interface IFoundryResponseSessionFactory
{
    Task<IFoundryResponseSession> CreateAsync(CancellationToken cancellationToken);
}
