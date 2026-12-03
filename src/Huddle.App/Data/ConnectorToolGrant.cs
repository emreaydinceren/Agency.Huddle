namespace Agency.Huddle.App.Data;

/// <summary>One connector tool the Human always allowed for an Agent: the MCP server and the tool, matched exactly, and when it was granted.</summary>
/// <param name="Server">The MCP server's name as the Adapter reports it; empty when it did not report one.</param>
/// <param name="Tool">The tool's full name as the Adapter reports it.</param>
/// <param name="GrantedAt">The moment the Human granted it, in UTC; <see langword="null"/> when the stored date cannot be read, so the grant is still listed and removable.</param>
public sealed record ConnectorToolGrant(string Server, string Tool, DateTimeOffset? GrantedAt);
