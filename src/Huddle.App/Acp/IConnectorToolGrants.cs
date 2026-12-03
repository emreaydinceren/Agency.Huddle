namespace Agency.Huddle.App.Acp;

/// <summary>
/// The connector tools the Human always allowed for each Agent, as the permission handler reads and writes them. A grant is per
/// Agent and per exact tool (MCP server and tool name) and is kept until the Human removes it or switches the Agent's connectors off.
/// </summary>
internal interface IConnectorToolGrants
{
    /// <summary>Whether the Human always allowed this exact tool for the Agent.</summary>
    /// <param name="personaName">The Agent's name.</param>
    /// <param name="server">The MCP server's name; empty when the call carried none.</param>
    /// <param name="tool">The tool's name.</param>
    /// <returns><see langword="true"/> when a grant exists.</returns>
    bool IsAlwaysAllowed(string personaName, string server, string tool);

    /// <summary>Records an always-allow the Human just confirmed.</summary>
    /// <param name="personaName">The Agent's name.</param>
    /// <param name="server">The MCP server's name; empty when the call carried none.</param>
    /// <param name="tool">The tool's name.</param>
    /// <returns><see langword="true"/> when the grant now exists; <see langword="false"/> when it could not be kept (connectors off, no such Agent).</returns>
    bool AlwaysAllow(string personaName, string server, string tool);
}
