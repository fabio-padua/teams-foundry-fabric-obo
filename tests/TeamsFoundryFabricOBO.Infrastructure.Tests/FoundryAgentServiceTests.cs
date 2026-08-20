using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using TeamsFoundryFabricOBO.Application;
using TeamsFoundryFabricOBO.Infrastructure.Foundry;

namespace TeamsFoundryFabricOBO.Infrastructure.Tests;

public sealed class FoundryAgentServiceTests
{
    [Fact]
    public async Task ExecutesFunctionAndReturnsFinalTextWithoutSendingTokenToFoundry()
    {
        var session = new ScriptedSession(
            new FoundryTurn(
                "response-1",
                string.Empty,
                [new("call-1", FunctionNames.GetSalesSummary, "{}")]),
            new FoundryTurn("response-2", "Sales were 42.", []));
        var dispatcher = new RecordingDispatcher();
        var service = CreateService(session, dispatcher);
        var user = new DelegatedUserSqlContext("secret-token", "user-1");

        AgentReply reply = await service.RunAsync(
            new AgentRequest("How were sales?", "correlation-1", user),
            CancellationToken.None);

        Assert.Equal("Sales were 42.", reply.Text);
        Assert.Equal("How were sales?", session.UserPrompt);
        Assert.DoesNotContain("secret-token", session.UserPrompt, StringComparison.Ordinal);
        Assert.Same(user, dispatcher.Request?.DelegatedUser);
        Assert.Single(session.Outputs!);
        Assert.DoesNotContain(
            "secret-token",
            session.Outputs![0].OutputJson,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task StopsAfterMaximumFunctionRounds()
    {
        FoundryTurn repeated = new(
            "response",
            string.Empty,
            [new("call", FunctionNames.GetSalesSummary, "{}")]);
        var session = new RepeatingSession(repeated);
        var service = CreateService(session, new RecordingDispatcher(), maxRounds: 2);

        InvalidOperationException exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.RunAsync(
                new AgentRequest(
                    "Question",
                    "correlation",
                    new DelegatedUserSqlContext("token", "user")),
                CancellationToken.None));

        Assert.Contains("maximum", exception.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(2, session.OutputRounds);
    }

    [Fact]
    public async Task AcceptsFinalTextAfterExactlyMaximumFunctionRounds()
    {
        var session = new SequenceSession(
        [
            new FoundryTurn(
                "response-1",
                string.Empty,
                [new("call-1", FunctionNames.GetSalesSummary, "{}")]),
            new FoundryTurn(
                "response-2",
                string.Empty,
                [new("call-2", FunctionNames.GetTopProducts, "{}")]),
            new FoundryTurn("response-3", "Completed at the limit.", [])
        ]);
        var service = CreateService(session, new RecordingDispatcher(), maxRounds: 2);

        AgentReply reply = await service.RunAsync(
            new AgentRequest(
                "Question",
                "correlation",
                new DelegatedUserSqlContext("token", "user")),
            CancellationToken.None);

        Assert.Equal("Completed at the limit.", reply.Text);
        Assert.Equal(2, session.OutputRounds);
    }

    [Fact]
    public async Task RejectsExcessiveFunctionFanOut()
    {
        FoundryFunctionCall[] calls = Enumerable.Range(1, 5)
            .Select(index => new FoundryFunctionCall(
                $"call-{index}",
                FunctionNames.GetSalesSummary,
                "{}"))
            .ToArray();
        var session = new RepeatingSession(
            new FoundryTurn("response", string.Empty, calls));
        var dispatcher = new RecordingDispatcher();
        var service = CreateService(session, dispatcher);

        InvalidOperationException exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.RunAsync(
                new AgentRequest(
                    "Question",
                    "correlation",
                    new DelegatedUserSqlContext("token", "user")),
                CancellationToken.None));

        Assert.Contains("maximum is 4", exception.Message, StringComparison.Ordinal);
        Assert.Null(dispatcher.Request);
    }

    [Fact]
    public async Task RejectsExcessiveTotalCallsAcrossRounds()
    {
        var session = new SequenceSession(
        [
            CreateFunctionTurn("response-1", 3, 0),
            CreateFunctionTurn("response-2", 3, 3)
        ]);
        var dispatcher = new RecordingDispatcher();
        var service = CreateService(
            session,
            dispatcher,
            maxRounds: 3,
            maxCallsPerRound: 4,
            maxTotalCalls: 5);

        InvalidOperationException exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.RunAsync(
                new AgentRequest(
                    "Question",
                    "correlation",
                    new DelegatedUserSqlContext("token", "user")),
                CancellationToken.None));

        Assert.Contains("maximum of 5", exception.Message, StringComparison.Ordinal);
        Assert.Equal(3, dispatcher.CallCount);
    }

    [Fact]
    public async Task TranslatesInternalCancellationToTimeout()
    {
        var service = CreateService(
            new CancelledSession(),
            new RecordingDispatcher(),
            timeoutSeconds: 1);

        TimeoutException exception = await Assert.ThrowsAsync<TimeoutException>(
            () => service.RunAsync(
                new AgentRequest(
                    "Question",
                    "correlation",
                    new DelegatedUserSqlContext("token", "user")),
                CancellationToken.None));

        Assert.Contains("1 seconds", exception.Message, StringComparison.Ordinal);
    }

    private static FoundryAgentService CreateService(
        IFoundryResponseSession session,
        IAgentFunctionDispatcher dispatcher,
        int maxRounds = 6,
        int maxCallsPerRound = 4,
        int maxTotalCalls = 8,
        int timeoutSeconds = 30) =>
        new(
            new FixedSessionFactory(session),
            dispatcher,
            Options.Create(new FoundryOptions
            {
                ProjectEndpoint = "https://example.ai.azure.com/api/projects/sample",
                AgentName = "agent",
                AgentVersion = "1",
                MaxFunctionRounds = maxRounds,
                MaxCallsPerRound = maxCallsPerRound,
                MaxTotalCalls = maxTotalCalls,
                RunTimeoutSeconds = timeoutSeconds
            }),
            NullLogger<FoundryAgentService>.Instance);

    private sealed class FixedSessionFactory(IFoundryResponseSession session)
        : IFoundryResponseSessionFactory
    {
        public Task<IFoundryResponseSession> CreateAsync(
            CancellationToken cancellationToken) =>
            Task.FromResult(session);
    }

    private sealed class RecordingDispatcher : IAgentFunctionDispatcher
    {
        public FunctionCallRequest? Request { get; private set; }

        public int CallCount { get; private set; }

        public Task<string> DispatchAsync(
            FunctionCallRequest request,
            CancellationToken cancellationToken)
        {
            Request = request;
            CallCount++;
            return Task.FromResult("""{"rows":[{"value":42}]}""");
        }
    }

    private sealed class ScriptedSession(FoundryTurn first, FoundryTurn second)
        : IFoundryResponseSession
    {
        public string UserPrompt { get; private set; } = string.Empty;

        public IReadOnlyList<FoundryFunctionOutput>? Outputs { get; private set; }

        public Task<FoundryTurn> SendUserMessageAsync(
            string prompt,
            CancellationToken cancellationToken)
        {
            UserPrompt = prompt;
            return Task.FromResult(first);
        }

        public Task<FoundryTurn> SendFunctionOutputsAsync(
            string previousResponseId,
            IReadOnlyList<FoundryFunctionOutput> outputs,
            CancellationToken cancellationToken)
        {
            Outputs = outputs;
            return Task.FromResult(second);
        }
    }

    private sealed class RepeatingSession(FoundryTurn turn) : IFoundryResponseSession
    {
        public int OutputRounds { get; private set; }

        public Task<FoundryTurn> SendUserMessageAsync(
            string prompt,
            CancellationToken cancellationToken) =>
            Task.FromResult(turn);

        public Task<FoundryTurn> SendFunctionOutputsAsync(
            string previousResponseId,
            IReadOnlyList<FoundryFunctionOutput> outputs,
            CancellationToken cancellationToken)
        {
            OutputRounds++;
            return Task.FromResult(turn with { ResponseId = $"response-{OutputRounds}" });
        }
    }

    private sealed class SequenceSession(IReadOnlyList<FoundryTurn> turns)
        : IFoundryResponseSession
    {
        private int _index;

        public int OutputRounds { get; private set; }

        public Task<FoundryTurn> SendUserMessageAsync(
            string prompt,
            CancellationToken cancellationToken)
        {
            _index = 1;
            return Task.FromResult(turns[0]);
        }

        public Task<FoundryTurn> SendFunctionOutputsAsync(
            string previousResponseId,
            IReadOnlyList<FoundryFunctionOutput> outputs,
            CancellationToken cancellationToken)
        {
            OutputRounds++;
            return Task.FromResult(turns[_index++]);
        }
    }

    private sealed class CancelledSession : IFoundryResponseSession
    {
        public async Task<FoundryTurn> SendUserMessageAsync(
            string prompt,
            CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            throw new InvalidOperationException("Unreachable.");
        }

        public Task<FoundryTurn> SendFunctionOutputsAsync(
            string previousResponseId,
            IReadOnlyList<FoundryFunctionOutput> outputs,
            CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Unreachable.");
    }

    private static FoundryTurn CreateFunctionTurn(
        string responseId,
        int count,
        int offset) =>
        new(
            responseId,
            string.Empty,
            Enumerable.Range(1 + offset, count)
                .Select(index => new FoundryFunctionCall(
                    $"call-{index}",
                    FunctionNames.GetSalesSummary,
                    "{}"))
                .ToArray());
}
