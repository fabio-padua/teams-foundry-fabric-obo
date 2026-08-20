using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TeamsFoundryFabricOBO.Application;

namespace TeamsFoundryFabricOBO.Infrastructure.Foundry;

public sealed class FoundryAgentService(
    IFoundryResponseSessionFactory sessionFactory,
    IAgentFunctionDispatcher functionDispatcher,
    IOptions<FoundryOptions> options,
    ILogger<FoundryAgentService> logger) : IFoundryAgentService
{
    public async Task<AgentReply> RunAsync(
        AgentRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Prompt);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.CorrelationId);

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(options.Value.RunTimeoutSeconds));

        try
        {
            IFoundryResponseSession session = await sessionFactory.CreateAsync(
                deadline.Token).ConfigureAwait(false);
            FoundryTurn turn = await session.SendUserMessageAsync(
                request.Prompt,
                deadline.Token).ConfigureAwait(false);
            int completedRounds = 0;
            int totalCalls = 0;

            while (true)
            {
                if (turn.FunctionCalls.Count == 0)
                {
                    if (string.IsNullOrWhiteSpace(turn.Text))
                    {
                        throw new InvalidOperationException(
                            "Foundry returned neither text nor function calls.");
                    }

                    return new AgentReply(turn.Text, turn.ResponseId);
                }

                if (completedRounds >= options.Value.MaxFunctionRounds)
                {
                    throw new InvalidOperationException(
                        $"Foundry exceeded the maximum of {options.Value.MaxFunctionRounds} " +
                        "function-call rounds.");
                }

                if (turn.FunctionCalls.Count > options.Value.MaxCallsPerRound)
                {
                    throw new InvalidOperationException(
                        $"Foundry requested {turn.FunctionCalls.Count} functions in one round; " +
                        $"the maximum is {options.Value.MaxCallsPerRound}.");
                }

                if (turn.FunctionCalls.Select(call => call.CallId).Distinct().Count() !=
                    turn.FunctionCalls.Count)
                {
                    throw new InvalidOperationException(
                        "Foundry returned duplicate function call identifiers.");
                }

                totalCalls += turn.FunctionCalls.Count;
                if (totalCalls > options.Value.MaxTotalCalls)
                {
                    throw new InvalidOperationException(
                        $"Foundry exceeded the maximum of {options.Value.MaxTotalCalls} " +
                        "function calls per request.");
                }

                FoundryFunctionOutput[] outputs = await Task.WhenAll(
                    turn.FunctionCalls.Select(call =>
                        ExecuteFunctionAsync(call, request, deadline.Token))).ConfigureAwait(false);

                completedRounds++;
                turn = await session.SendFunctionOutputsAsync(
                    turn.ResponseId,
                    outputs,
                    deadline.Token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException exception)
            when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException(
                $"Foundry did not complete within {options.Value.RunTimeoutSeconds} seconds.",
                exception);
        }
    }

    private async Task<FoundryFunctionOutput> ExecuteFunctionAsync(
        FoundryFunctionCall call,
        AgentRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            string output = await functionDispatcher.DispatchAsync(
                new FunctionCallRequest(
                    call.Name,
                    call.ArgumentsJson,
                    call.CallId,
                    request.DelegatedUser),
                cancellationToken).ConfigureAwait(false);

            return new FoundryFunctionOutput(call.CallId, output);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "Function {FunctionName} failed. CorrelationId={CorrelationId}, CallId={CallId}",
                call.Name,
                request.CorrelationId,
                call.CallId);

            string safeOutput = JsonSerializer.Serialize(new
            {
                error = "tool_execution_failed",
                retryable = false
            });

            return new FoundryFunctionOutput(call.CallId, safeOutput);
        }
    }
}
