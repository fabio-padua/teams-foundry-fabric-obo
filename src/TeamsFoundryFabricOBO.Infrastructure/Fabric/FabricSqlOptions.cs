namespace TeamsFoundryFabricOBO.Infrastructure.Fabric;

public sealed class FabricSqlOptions
{
    public const string SectionName = "FabricSql";

    public required string Server { get; init; }

    public required string Database { get; init; }

    public int CommandTimeoutSeconds { get; init; } = 15;

    public void Validate()
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(Server);
        ArgumentException.ThrowIfNullOrWhiteSpace(Database);

        string host = Server.Split(',', 2, StringSplitOptions.TrimEntries)[0];
        if (!host.EndsWith(
                ".datawarehouse.fabric.microsoft.com",
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "FabricSql:Server must be a Fabric Warehouse or SQL analytics endpoint host.");
        }

        if (CommandTimeoutSeconds is < 1 or > 60)
        {
            throw new InvalidOperationException(
                "FabricSql:CommandTimeoutSeconds must be between 1 and 60.");
        }
    }
}
