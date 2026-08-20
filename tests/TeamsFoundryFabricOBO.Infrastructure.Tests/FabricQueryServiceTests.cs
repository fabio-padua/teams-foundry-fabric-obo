using System.Data.Common;
using TeamsFoundryFabricOBO.Application;
using TeamsFoundryFabricOBO.Infrastructure.Fabric;

namespace TeamsFoundryFabricOBO.Infrastructure.Tests;

public sealed class FabricQueryServiceTests
{
    [Fact]
    public async Task SalesSummaryUsesFixedParameterizedSql()
    {
        var executor = new RecordingExecutor();
        var service = new FabricQueryService(executor);
        var user = new DelegatedUserSqlContext("token", "user");

        await service.GetSalesSummaryAsync(
            new SalesSummaryQuery(
                new DateOnly(2026, 1, 1),
                new DateOnly(2026, 1, 31),
                "East'; DROP TABLE app.SalesOrders;--"),
            user,
            CancellationToken.None);

        Assert.Contains("[app].[v_SalesOrders]", executor.CommandText, StringComparison.Ordinal);
        Assert.DoesNotContain("DROP TABLE", executor.CommandText, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(executor.Parameters, parameter =>
            parameter.Name == "@region" &&
            Equals(parameter.Value, "East'; DROP TABLE app.SalesOrders;--"));
        Assert.Same(user, executor.DelegatedUser);
    }

    [Fact]
    public void RejectsNonFabricWarehouseHost()
    {
        var options = new FabricSqlOptions
        {
            Server = "attacker.example.com",
            Database = "Sales"
        };

        Assert.Throws<InvalidOperationException>(options.Validate);
    }

    private sealed class RecordingExecutor : IFabricSqlExecutor
    {
        public DelegatedUserSqlContext? DelegatedUser { get; private set; }

        public string CommandText { get; private set; } = string.Empty;

        public IReadOnlyList<SqlParameterValue> Parameters { get; private set; } = [];

        public Task<IReadOnlyList<T>> QueryAsync<T>(
            DelegatedUserSqlContext delegatedUser,
            string commandText,
            IReadOnlyList<SqlParameterValue> parameters,
            Func<DbDataReader, T> map,
            CancellationToken cancellationToken)
        {
            DelegatedUser = delegatedUser;
            CommandText = commandText;
            Parameters = parameters;
            IReadOnlyList<T> rows = [];
            return Task.FromResult(rows);
        }
    }
}
