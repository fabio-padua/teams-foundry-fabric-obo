using System.Text.Json;
using System.Text.Json.Serialization;

namespace TeamsFoundryFabricOBO.Application;

public sealed class AgentFunctionDispatcher(IFabricQueryService fabricQueries) : IAgentFunctionDispatcher
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public async Task<string> DispatchAsync(
        FunctionCallRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        return request.Name switch
        {
            FunctionNames.GetSalesSummary =>
                await DispatchSalesSummaryAsync(request, cancellationToken).ConfigureAwait(false),
            FunctionNames.GetTopProducts =>
                await DispatchTopProductsAsync(request, cancellationToken).ConfigureAwait(false),
            _ => SerializeError("unknown_function", $"Function '{request.Name}' is not available.")
        };
    }

    private async Task<string> DispatchSalesSummaryAsync(
        FunctionCallRequest request,
        CancellationToken cancellationToken)
    {
        SalesSummaryArguments? arguments = Deserialize<SalesSummaryArguments>(request.ArgumentsJson);
        if (arguments is null)
        {
            return SerializeError("invalid_arguments", "A JSON object is required.");
        }

        string? validationError = ValidateDateRange(arguments.StartDate, arguments.EndDate);
        if (validationError is not null)
        {
            return SerializeError("invalid_arguments", validationError);
        }

        string? region = NormalizeRegion(arguments.Region);
        if (arguments.Region is not null && region is null)
        {
            return SerializeError("invalid_arguments", "Region must contain 1 to 100 characters.");
        }

        IReadOnlyList<SalesSummaryRow> rows = await fabricQueries.GetSalesSummaryAsync(
            new SalesSummaryQuery(arguments.StartDate, arguments.EndDate, region),
            request.DelegatedUser,
            cancellationToken).ConfigureAwait(false);

        return JsonSerializer.Serialize(new { rows }, JsonOptions);
    }

    private async Task<string> DispatchTopProductsAsync(
        FunctionCallRequest request,
        CancellationToken cancellationToken)
    {
        TopProductsArguments? arguments = Deserialize<TopProductsArguments>(request.ArgumentsJson);
        if (arguments is null)
        {
            return SerializeError("invalid_arguments", "A JSON object is required.");
        }

        string? validationError = ValidateDateRange(arguments.StartDate, arguments.EndDate);
        if (validationError is not null)
        {
            return SerializeError("invalid_arguments", validationError);
        }

        if (arguments.Limit is < 1 or > 20)
        {
            return SerializeError("invalid_arguments", "Limit must be between 1 and 20.");
        }

        string? region = NormalizeRegion(arguments.Region);
        if (arguments.Region is not null && region is null)
        {
            return SerializeError("invalid_arguments", "Region must contain 1 to 100 characters.");
        }

        IReadOnlyList<TopProductRow> rows = await fabricQueries.GetTopProductsAsync(
            new TopProductsQuery(
                arguments.StartDate,
                arguments.EndDate,
                region,
                arguments.Limit),
            request.DelegatedUser,
            cancellationToken).ConfigureAwait(false);

        return JsonSerializer.Serialize(new { rows }, JsonOptions);
    }

    private static T? Deserialize<T>(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<T>(json, JsonOptions);
        }
        catch (JsonException)
        {
            return default;
        }
    }

    private static string? ValidateDateRange(DateOnly startDate, DateOnly endDate)
    {
        if (startDate == default || endDate == default)
        {
            return "Start date and end date are required.";
        }

        if (startDate > endDate)
        {
            return "Start date must not be after end date.";
        }

        return endDate.DayNumber - startDate.DayNumber > 366
            ? "Date range must not exceed 366 days."
            : null;
    }

    private static string? NormalizeRegion(string? region)
    {
        if (region is null)
        {
            return null;
        }

        string value = region.Trim();
        return value.Length is > 0 and <= 100 ? value : null;
    }

    private static string SerializeError(string code, string message) =>
        JsonSerializer.Serialize(new { error = code, message }, JsonOptions);

    private sealed record SalesSummaryArguments(
        DateOnly StartDate,
        DateOnly EndDate,
        string? Region);

    private sealed record TopProductsArguments(
        DateOnly StartDate,
        DateOnly EndDate,
        string? Region,
        int Limit = 10);
}
