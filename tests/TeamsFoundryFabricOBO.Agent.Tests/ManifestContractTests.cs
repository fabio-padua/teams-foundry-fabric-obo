using System.Text.Json;

namespace TeamsFoundryFabricOBO.Agent.Tests;

public sealed class ManifestContractTests
{
    private static readonly string RepositoryRoot = Path.GetFullPath(
        Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));

    [Fact]
    public void TeamsManifestSupportsOnlySsoCapableScopes()
    {
        using JsonDocument manifest = ReadJson("appPackage", "manifest.json");
        JsonElement scopes = manifest.RootElement
            .GetProperty("bots")[0]
            .GetProperty("scopes");

        string[] values = scopes.EnumerateArray()
            .Select(item => item.GetString()!)
            .ToArray();

        Assert.Equal(["personal"], values);
        Assert.DoesNotContain("groupChat", values);
        Assert.DoesNotContain("team", values);
        Assert.Equal(
            "api://botid-${{BOT_APP_CLIENT_ID}}",
            manifest.RootElement
                .GetProperty("webApplicationInfo")
                .GetProperty("resource")
                .GetString());
    }

    [Fact]
    public void EntraManifestRequestsDelegatedAzureSqlPermission()
    {
        using JsonDocument manifest = ReadJson(
            "entra",
            "app-registration.manifest.template.json");
        JsonElement sqlAccess = manifest.RootElement
            .GetProperty("requiredResourceAccess")
            .EnumerateArray()
            .Single(item =>
                item.GetProperty("resourceAppId").GetString() ==
                "022907d3-0f1b-48f7-badc-1ba6abab6d66");

        JsonElement permission = sqlAccess.GetProperty("resourceAccess")[0];
        Assert.Equal(
            "c39ef2d1-04ce-46dc-8b5f-e9a5c60f0fc9",
            permission.GetProperty("id").GetString());
        Assert.Equal("Scope", permission.GetProperty("type").GetString());
    }

    private static JsonDocument ReadJson(params string[] path) =>
        JsonDocument.Parse(File.ReadAllText(
            Path.Combine([RepositoryRoot, .. path])));
}
