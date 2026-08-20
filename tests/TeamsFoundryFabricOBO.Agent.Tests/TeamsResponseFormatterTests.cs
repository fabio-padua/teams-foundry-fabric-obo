using TeamsFoundryFabricOBO.Agent;

namespace TeamsFoundryFabricOBO.Agent.Tests;

public sealed class TeamsResponseFormatterTests
{
    [Fact]
    public void PreservesShortResponses()
    {
        Assert.Equal("hello", TeamsResponseFormatter.Format("hello"));
    }

    [Fact]
    public void TruncatesLargeResponsesWithinTeamsBudget()
    {
        string result = TeamsResponseFormatter.Format(
            new string('x', TeamsResponseFormatter.MaximumLength + 100));

        Assert.Equal(TeamsResponseFormatter.MaximumLength, result.Length);
        Assert.EndsWith(
            "_Response truncated. Refine the question to reduce the result._",
            result,
            StringComparison.Ordinal);
    }
}
