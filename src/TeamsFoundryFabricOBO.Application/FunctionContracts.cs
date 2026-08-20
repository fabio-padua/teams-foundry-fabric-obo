namespace TeamsFoundryFabricOBO.Application;

public static class FunctionNames
{
    public const string GetSalesSummary = "get_sales_summary";
    public const string GetTopProducts = "get_top_products";
}

public sealed record FunctionCallRequest(
    string Name,
    string ArgumentsJson,
    string CallId,
    DelegatedUserSqlContext DelegatedUser);

public interface IAgentFunctionDispatcher
{
    Task<string> DispatchAsync(FunctionCallRequest request, CancellationToken cancellationToken);
}
