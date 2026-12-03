namespace Agency.Huddle.App.Feed;

/// <summary>The Human always allowed a connector tool for an Agent, or removed that always-allow (docs/adr/0117).</summary>
/// <param name="Name">The Agent's name.</param>
/// <param name="Server">The MCP server's name as the Adapter reported it; empty when none was reported.</param>
/// <param name="Tool">The tool's name as the Adapter reported it.</param>
/// <param name="Granted"><see langword="true"/> when the tool was always allowed, <see langword="false"/> when the always-allow was removed.</param>
internal sealed record AgentConnectorToolGrantPayload(string Name, string Server, string Tool, bool Granted) : FeedPayload;
