using System.Text.Json;
using TeamsFoundryFabricOBO.Application;

namespace TeamsFoundryFabricOBO.Application.Tests;

public sealed class AgentFunctionDispatcherTests
{
    [Fact]
    public async Task DispatchesSalesSummaryWithoutExposingToken()
    {
        var queries = new RecordingFabricQueries();
        var dispatcher = new AgentFunctionDispatcher(queries);
        var user = new DelegatedUserSqlContext("secret-token", "user-1");

        string output = await dispatcher.DispatchAsync(
            new FunctionCallRequest(
                FunctionNames.GetSalesSummary,
                """
                {"startDate":"2026-01-01","endDate":"2026-01-31","region":"  East  "}
                """,
                "call-1",
                user),
            CancellationToken.None);

        Assert.NotNull(queries.SalesSummaryQuery);
        Assert.Equal("East", queries.SalesSummaryQuery.Region);
        Assert.Same(user, queries.DelegatedUser);
        Assert.DoesNotContain("secret-token", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RejectsDateRangesLongerThanOneYear()
    {
        var dispatcher = new AgentFunctionDispatcher(new RecordingFabricQueries());

        string output = await dispatcher.DispatchAsync(
            new FunctionCallRequest(
                FunctionNames.GetSalesSummary,
                """
                {"startDate":"2024-01-01","endDate":"2026-01-01","region":null}
                """,
                "call-2",
                new DelegatedUserSqlContext("token", "user")),
            CancellationToken.None);

        using JsonDocument json = JsonDocument.Parse(output);
        Assert.Equal("invalid_arguments", json.RootElement.GetProperty("error").GetString());
    }

    [Fact]
    public async Task RejectsTopProductLimitsOutsideAllowlist()
    {
        var dispatcher = new AgentFunctionDispatcher(new RecordingFabricQueries());

        string output = await dispatcher.DispatchAsync(
            new FunctionCallRequest(
                FunctionNames.GetTopProducts,
                """
                {"startDate":"2026-01-01","endDate":"2026-01-31","region":null,"limit":1000}
                """,
                "call-3",
                new DelegatedUserSqlContext("token", "user")),
            CancellationToken.None);

        using JsonDocument json = JsonDocument.Parse(output);
        Assert.Equal("invalid_arguments", json.RootElement.GetProperty("error").GetString());
    }

    [Fact]
    public void DelegatedContextRedactsTokenFromSerializationAndLogs()
    {
        var context = new DelegatedUserSqlContext("secret-token", "user-1");

        string json = JsonSerializer.Serialize(context);

        Assert.DoesNotContain("secret-token", json, StringComparison.Ordinal);
        Assert.DoesNotContain("secret-token", context.ToString(), StringComparison.Ordinal);
        Assert.Contains("[REDACTED]", context.ToString(), StringComparison.Ordinal);
    }

    private sealed class RecordingFabricQueries : IFabricQueryService
    {
        public SalesSummaryQuery? SalesSummaryQuery { get; private set; }

        public DelegatedUserSqlContext? DelegatedUser { get; private set; }

        public Task<IReadOnlyList<SalesSummaryRow>> GetSalesSummaryAsync(
            SalesSummaryQuery query,
            DelegatedUserSqlContext delegatedUser,
            CancellationToken cancellationToken)
        {
            SalesSummaryQuery = query;
            DelegatedUser = delegatedUser;
            IReadOnlyList<SalesSummaryRow> rows =
                [new("East", 2, 125.50m)];
            return Task.FromResult(rows);
        }

        public Task<IReadOnlyList<TopProductRow>> GetTopProductsAsync(
            TopProductsQuery query,
            DelegatedUserSqlContext delegatedUser,
            CancellationToken cancellationToken)
        {
            IReadOnlyList<TopProductRow> rows = [];
            return Task.FromResult(rows);
        }
    }
}
