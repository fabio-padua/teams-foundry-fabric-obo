namespace TeamsFoundryFabricOBO.Application;

public sealed record SalesSummaryQuery(
    DateOnly StartDate,
    DateOnly EndDate,
    string? Region);

public sealed record SalesSummaryRow(
    string Region,
    long OrderCount,
    decimal TotalAmount);

public sealed record TopProductsQuery(
    DateOnly StartDate,
    DateOnly EndDate,
    string? Region,
    int Limit);

public sealed record TopProductRow(
    string ProductName,
    long UnitsSold,
    decimal TotalAmount);

public interface IFabricQueryService
{
    Task<IReadOnlyList<SalesSummaryRow>> GetSalesSummaryAsync(
        SalesSummaryQuery query,
        DelegatedUserSqlContext delegatedUser,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<TopProductRow>> GetTopProductsAsync(
        TopProductsQuery query,
        DelegatedUserSqlContext delegatedUser,
        CancellationToken cancellationToken);
}
