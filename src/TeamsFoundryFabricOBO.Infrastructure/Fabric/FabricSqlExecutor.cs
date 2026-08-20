using System.Data;
using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TeamsFoundryFabricOBO.Application;

namespace TeamsFoundryFabricOBO.Infrastructure.Fabric;

public sealed record SqlParameterValue(
    string Name,
    SqlDbType Type,
    object Value,
    int? Size = null);

public interface IFabricSqlExecutor
{
    Task<IReadOnlyList<T>> QueryAsync<T>(
        DelegatedUserSqlContext delegatedUser,
        string commandText,
        IReadOnlyList<SqlParameterValue> parameters,
        Func<DbDataReader, T> map,
        CancellationToken cancellationToken);
}

public sealed class FabricSqlExecutor(
    IFabricSqlConnectionFactory connections,
    IOptions<FabricSqlOptions> options,
    ILogger<FabricSqlExecutor> logger) : IFabricSqlExecutor
{
    private const int MaxAttempts = 3;

    public async Task<IReadOnlyList<T>> QueryAsync<T>(
        DelegatedUserSqlContext delegatedUser,
        string commandText,
        IReadOnlyList<SqlParameterValue> parameters,
        Func<DbDataReader, T> map,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(commandText);
        ArgumentNullException.ThrowIfNull(parameters);
        ArgumentNullException.ThrowIfNull(map);

        for (int attempt = 1; ; attempt++)
        {
            try
            {
                await using SqlConnection connection =
                    await connections.OpenAsync(delegatedUser, cancellationToken).ConfigureAwait(false);
                await using SqlCommand command = connection.CreateCommand();
                command.CommandText = commandText;
                command.CommandTimeout = options.Value.CommandTimeoutSeconds;

                foreach (SqlParameterValue parameter in parameters)
                {
                    SqlParameter sqlParameter = command.Parameters.Add(parameter.Name, parameter.Type);
                    if (parameter.Size is int size)
                    {
                        sqlParameter.Size = size;
                    }

                    sqlParameter.Value = parameter.Value;
                }

                var rows = new List<T>();
                await using DbDataReader reader = await command.ExecuteReaderAsync(
                    CommandBehavior.SingleResult | CommandBehavior.SequentialAccess,
                    cancellationToken).ConfigureAwait(false);

                while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                {
                    rows.Add(map(reader));
                }

                return rows;
            }
            catch (SqlException exception)
                when (attempt < MaxAttempts && IsTransient(exception))
            {
                TimeSpan delay = TimeSpan.FromSeconds(attempt * 2);
                logger.LogWarning(
                    "Transient Fabric SQL error {ErrorNumber}; retrying attempt {NextAttempt} after {Delay}.",
                    exception.Number,
                    attempt + 1,
                    delay);
                await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private static bool IsTransient(SqlException exception) =>
        exception.Number is 24804 or 6005 or 6008 or 40613 or 40197 or 40501 or
            49918 or 49919 or 49920 or 10928 or 10929 or 10053 or 10054 or 10060;
}
