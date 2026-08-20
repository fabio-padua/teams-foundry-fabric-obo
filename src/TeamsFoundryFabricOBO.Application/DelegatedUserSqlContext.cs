using System.Text.Json.Serialization;

namespace TeamsFoundryFabricOBO.Application;

public sealed class DelegatedUserSqlContext
{
    public DelegatedUserSqlContext(string accessToken, string userKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(accessToken);
        ArgumentException.ThrowIfNullOrWhiteSpace(userKey);

        AccessToken = accessToken;
        UserKey = userKey;
    }

    [JsonIgnore]
    public string AccessToken { get; }

    public string UserKey { get; }

    public override string ToString() => $"DelegatedUserSqlContext(UserKey={UserKey}, AccessToken=[REDACTED])";
}
