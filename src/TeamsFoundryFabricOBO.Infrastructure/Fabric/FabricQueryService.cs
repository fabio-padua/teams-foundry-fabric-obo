using System.Data;
using System.Data.Common;
using TeamsFoundryFabricOBO.Application;

namespace TeamsFoundryFabricOBO.Infrastructure.Fabric;

public sealed class FabricQueryService(IFabricSqlExecutor executor) : IFabricQueryService
{
    private const string SalesSummarySql = """
        SELECT TOP (100)
            [Region],
            COUNT_BIG([OrderId]) AS [OrderCount],
            SUM([Amount]) AS [TotalAmount]
        FROM [app].[v_SalesOrders]
        WHERE [OrderDate] >= @startDate
          AND [OrderDate] < DATEADD(day, 1, @endDate)
          AND (@region IS NULL OR [Region] = @region)
        GROUP BY [Region]
        ORDER BY [TotalAmount] DESC, [Region] ASC;
        """;

    private const string TopProductsSql = """
        SELECT TOP (@limit)
            [ProductName],
            SUM([Quantity]) AS [UnitsSold],
            SUM([Amount]) AS [TotalAmount]
        FROM [app].[v_SalesOrders]
        WHERE [OrderDate] >= @startDate
          AND [OrderDate] < DATEADD(day, 1, @endDate)
          AND (@region IS NULL OR [Region] = @region)
        GROUP BY [ProductName]
        ORDER BY [TotalAmount] DESC, [ProductName] ASC;
        """;

    public Task<IReadOnlyList<SalesSummaryRow>> GetSalesSummaryAsync(
        SalesSummaryQuery query,
        DelegatedUserSqlContext delegatedUser,
        CancellationToken cancellationToken) =>
        executor.QueryAsync(
            delegatedUser,
            SalesSummarySql,
            DateParameters(query.StartDate, query.EndDate, query.Region),
            MapSalesSummary,
            cancellationToken);

    public Task<IReadOnlyList<TopProductRow>> GetTopProductsAsync(
        TopProductsQuery query,
        DelegatedUserSqlContext delegatedUser,
        CancellationToken cancellationToken)
    {
        var parameters = DateParameters(query.StartDate, query.EndDate, query.Region).ToList();
        parameters.Add(new SqlParameterValue("@limit", SqlDbType.Int, query.Limit));

        return executor.QueryAsync(
            delegatedUser,
            TopProductsSql,
            parameters,
            MapTopProduct,
            cancellationToken);
    }

    private static IReadOnlyList<SqlParameterValue> DateParameters(
        DateOnly startDate,
        DateOnly endDate,
        string? region) =>
        [
            new("@startDate", SqlDbType.Date, startDate.ToDateTime(TimeOnly.MinValue)),
            new("@endDate", SqlDbType.Date, endDate.ToDateTime(TimeOnly.MinValue)),
            new("@region", SqlDbType.NVarChar, region is null ? DBNull.Value : region, 100)
        ];

    private static SalesSummaryRow MapSalesSummary(DbDataReader reader) =>
        new(
            reader.GetString(0),
            reader.GetInt64(1),
            reader.GetDecimal(2));

    private static TopProductRow MapTopProduct(DbDataReader reader) =>
        new(
            reader.GetString(0),
            reader.GetInt64(1),
            reader.GetDecimal(2));
}
