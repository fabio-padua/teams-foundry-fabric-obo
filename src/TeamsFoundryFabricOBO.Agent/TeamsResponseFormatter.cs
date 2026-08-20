namespace TeamsFoundryFabricOBO.Agent;

public static class TeamsResponseFormatter
{
    public const int MaximumLength = 20_000;

    public static string Format(string text)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);

        if (text.Length <= MaximumLength)
        {
            return text;
        }

        const string suffix = "\n\n_Response truncated. Refine the question to reduce the result._";
        return string.Concat(
            text.AsSpan(0, MaximumLength - suffix.Length),
            suffix);
    }
}
