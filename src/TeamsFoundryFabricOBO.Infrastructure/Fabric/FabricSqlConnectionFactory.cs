using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;
using TeamsFoundryFabricOBO.Application;

namespace TeamsFoundryFabricOBO.Infrastructure.Fabric;

public interface IFabricSqlConnectionFactory
{
    Task<SqlConnection> OpenAsync(
        DelegatedUserSqlContext delegatedUser,
        CancellationToken cancellationToken);
}

public sealed class FabricSqlConnectionFactory(IOptions<FabricSqlOptions> options)
    : IFabricSqlConnectionFactory
{
    public async Task<SqlConnection> OpenAsync(
        DelegatedUserSqlContext delegatedUser,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(delegatedUser);

        var builder = new SqlConnectionStringBuilder
        {
            DataSource = options.Value.Server,
            InitialCatalog = options.Value.Database,
            Encrypt = SqlConnectionEncryptOption.Mandatory,
            TrustServerCertificate = false,
            MultipleActiveResultSets = false,
            Pooling = false,
            ConnectTimeout = 15,
            ConnectRetryCount = 2,
            ConnectRetryInterval = 5,
            ApplicationName = "teams-foundry-fabric-obo"
        };

        var connection = new SqlConnection(builder.ConnectionString)
        {
            AccessToken = delegatedUser.AccessToken
        };

        try
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
            return connection;
        }
        catch
        {
            await connection.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }
}
