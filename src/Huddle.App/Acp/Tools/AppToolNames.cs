namespace Agency.Huddle.App.Acp.Tools;

/// <summary>How a tool's name looks once an Adapter has offered or reported it: bare, or behind an <c>mcp__{server}__</c> prefix.</summary>
internal static class AppToolNames
{
    /// <summary>The prefix an Adapter that uses one puts before Huddle's tool names.</summary>
    private const string TeamPrefix = "mcp__team__";

    /// <summary>The name a Huddle tool is offered under.</summary>
    /// <param name="toolName">The tool's bare name.</param>
    /// <param name="usesToolNamePrefix">Whether the Adapter names Huddle's tools behind the prefix.</param>
    /// <returns>The prefixed name, or the bare name for an Adapter without a prefix.</returns>
    public static string Offered(string toolName, bool usesToolNamePrefix)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(toolName);

        return usesToolNamePrefix ? TeamPrefix + toolName : toolName;
    }

    /// <summary>Whether <paramref name="name"/> is the tool <paramref name="toolName"/> as offered.</summary>
    /// <param name="name">A tool name as offered or as an Adapter reported it.</param>
    /// <param name="toolName">The tool's bare name.</param>
    /// <returns><see langword="true"/> for the bare name and for any name ending <c>__</c> and the bare name.</returns>
    public static bool Matches(string name, string toolName)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(toolName);

        return string.Equals(name, toolName, StringComparison.Ordinal)
            || name.EndsWith("__" + toolName, StringComparison.Ordinal);
    }
}
