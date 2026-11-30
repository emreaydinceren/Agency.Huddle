namespace Agency.Huddle.Acp.DotAcp;

using Microsoft.Extensions.Logging;
using StreamJsonRpc;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Agency.Huddle.Acp.Abstractions;
using Agency.Huddle.Acp.Hosting;

/// <summary>Hosts a connection to an ACP agent process using the dotacp client library.</summary>
public sealed partial class DotAcpAgentHost(
    AgentProcessOptions processOptions,
    IAgentProcessLauncher launcher,
    DotAcpHostOptions options,
    ILoggerFactory loggerFactory) : IAgentHost
{
    private readonly Lock gate = new Lock();

    private readonly ILogger logger = loggerFactory.CreateLogger<DotAcpAgentHost>();

    // Held apart because RegisterAndConfigureAsync's own "options" are the session's, not the host's.
    private readonly TimeSpan? cancelGrace = options.CancelGrace;

    private readonly WireOrderLedger ledger = new();

    private IAgentProcess? process;

    private dotacp.client.Connection? connection;

    private DotAcpClientAdapter? adapter;

    private NdjsonMethodRewriteStream? rewriteStream;

    private AgentHostInfo? info;

    private bool started;

    private bool advertisesSignIn;

    private bool disposed;

    public AgentHostInfo Info => this.info ?? throw new InvalidOperationException("Host not started.");

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        lock (this.gate)
        {
            if (this.started)
            {
                throw new InvalidOperationException("The host has already been started.");
            }

            this.started = true;
        }

        IAgentProcess launchedProcess = launcher.Launch(processOptions);
        this.process = launchedProcess;

        DotAcpClientAdapter clientAdapter = new DotAcpClientAdapter(loggerFactory.CreateLogger<DotAcpClientAdapter>(), this.ledger);
        this.adapter = clientAdapter;

        TraceSource? trace = null;
        if (options.TraceWire)
        {
            trace = new TraceSource("Agency.Huddle.Acp.Wire", SourceLevels.Verbose);
            trace.Listeners.Clear();
            trace.Listeners.Add(new LoggerTraceListener(loggerFactory.CreateLogger("Agency.Huddle.Acp.Wire")));
        }

        // Every host reads through the line stream: it counts each session/update into the ledger in
        // wire order (the Turn-completion barrier), and renames elicitation/create and notice updates
        // only for a host that advertised them (a host that never advertised sees its bytes unchanged). The connection
        // does not dispose the streams it was given, so DisposeAsync releases the wrapper itself (the
        // process pipe underneath is released by the process).
        NdjsonMethodRewriteStream agentOutput = new(launchedProcess.StandardOutput, this.ledger, options.AdvertiseElicitationForm, options.AdvertiseSessionNotices);
        this.rewriteStream = agentOutput;

        dotacp.client.Connection establishedConnection = dotacp.client.Connection.RunClient(
            clientAdapter,
            launchedProcess.StandardInput,
            agentOutput,
            trace) ?? throw new AgentException("Failed to create connection.");
        this.connection = establishedConnection;

        dotacp.protocol.ClientCapabilities clientCapabilities = options.AdvertiseElicitationForm
            ? new ElicitationClientCapabilities()
            : new dotacp.protocol.ClientCapabilities();
        clientCapabilities.Fs = new dotacp.protocol.FileSystemCapabilities
        {
            ReadTextFile = false,
            WriteTextFile = false,
        };
        clientCapabilities.Terminal = false;
        if (options.AdvertiseSessionNotices)
        {
            clientCapabilities.Session = new NoticeSessionCapabilities();
        }

        dotacp.protocol.InitializeResponse response = await establishedConnection.InitializeAsync(
            new dotacp.protocol.InitializeRequest
            {
                ProtocolVersion = dotacp.protocol.ProtocolMeta.Version,
                ClientCapabilities = clientCapabilities,
                ClientInfo = new dotacp.protocol.Implementation
                {
                    Name = options.ClientName,
                    Version = options.ClientVersion ?? "0.1.0",
                },
            },
            cancellationToken).ConfigureAwait(false);

        this.info = new AgentHostInfo(
            response.AgentInfo?.Name ?? "unknown",
            response.AgentInfo?.Version,
            (int)(ushort)response.ProtocolVersion,
            DotAcpAgentHost.MapAuthMethods(response.AuthMethods),
            response.AgentCapabilities?.LoadSession ?? false,
            response.AgentCapabilities?.SessionCapabilities?.Resume is not null,
            DotAcpAgentHost.MapPromptCapabilities(response.AgentCapabilities?.PromptCapabilities),
            response.AgentCapabilities?.SessionCapabilities?.Delete is not null);

        this.advertisesSignIn = response.AgentCapabilities?.Meta is { } capabilityMeta
            && capabilityMeta.ContainsKey("authStatus");

        _ = Task.Run(() => this.WatchForDisconnectAsync(clientAdapter, establishedConnection, launchedProcess), CancellationToken.None);
    }

    /// <summary>
    /// Gets a value indicating whether <c>initialize</c> advertised <c>agentCapabilities._meta.authStatus</c>, the marker of an
    /// agent that pushes its sign-in status (<c>_auth/status_update</c>). False before the host is started.
    /// </summary>
    public bool AdvertisesSignIn => Volatile.Read(ref this.advertisesSignIn);

    /// <summary>
    /// Reads whether the agent reports a person signed in. Answers <see cref="AgentSignInStatus.Unknown"/> at once when the
    /// agent never advertised that it reports identity; otherwise answers the latest push, waiting up to
    /// <paramref name="wait"/> for the first one. Only the status is kept, never the account details beside it.
    /// </summary>
    /// <param name="wait">The longest to wait for a first push.</param>
    /// <param name="cancellationToken">Ends the wait early, answering what is known so far.</param>
    /// <returns>The status, or <see cref="AgentSignInStatus.Unknown"/> when it cannot be determined.</returns>
    public async Task<AgentSignInStatus> ReadSignInStatusAsync(TimeSpan wait, CancellationToken cancellationToken)
    {
        DotAcpClientAdapter? activeAdapter = this.adapter;
        if (activeAdapter is null || !this.AdvertisesSignIn)
        {
            return AgentSignInStatus.Unknown;
        }

        return await activeAdapter.WaitForSignInAsync(wait, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IAgentSession> StartSessionAsync(AgentSessionOptions options, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(options);

        dotacp.client.Connection? activeConnection = this.connection;
        DotAcpClientAdapter? activeAdapter = this.adapter;
        if (!this.started || activeConnection is null || activeAdapter is null)
        {
            throw new InvalidOperationException("The host has not been started.");
        }

        dotacp.protocol.NewSessionRequest request = new dotacp.protocol.NewSessionRequest
        {
            Cwd = options.Cwd,
            McpServers = DotAcpAgentHost.BuildMcpServers(options),
            Meta = DotAcpAgentHost.BuildMeta(options),
        };

        // Until the session is registered, an update the agent sends for it is held rather than dropped (the scope ends
        // when this method returns, after RegisterAndConfigureAsync registered it, or when the call failed).
        using IDisposable starting = activeAdapter.BeginSessionStart();
        dotacp.protocol.NewSessionResponse response;
        try
        {
            response = await activeConnection.NewSessionAsync(request, cancellationToken).ConfigureAwait(false);
        }
        catch (RemoteInvocationException ex) when (ex.ErrorCode == (int)dotacp.protocol.ErrorCode.AuthenticationRequired)
        {
            throw new AgentAuthenticationRequiredException(this.Info.AuthMethods);
        }
        catch (RemoteInvocationException ex)
        {
            throw new AgentException($"session/new failed: {ex.Message}", ex);
        }

#pragma warning disable HAA0601 // The protocol id is a struct with an implicit conversion to string: a method call, not a boxing conversion.
        string sessionId = (string)response.SessionId;
#pragma warning restore HAA0601
        return await this.RegisterAndConfigureAsync(
            sessionId, activeConnection, activeAdapter, options, response.ConfigOptions, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Resumes a session by id (RS §6.4 A-1): built exactly like <see cref="StartSessionAsync"/> -
    /// the same request shape, the same sink registration, the same Model-then-Effort application -
    /// but over <c>session/resume</c>. <c>ResumeSessionResponse</c> carries no session id of its
    /// own (dotacp 2026.7.19): the caller keeps the id it asked for.
    /// </summary>
    public async Task<IAgentSession> ResumeSessionAsync(string sessionId, AgentSessionOptions options, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionId);
        ArgumentNullException.ThrowIfNull(options);

        dotacp.client.Connection? activeConnection = this.connection;
        DotAcpClientAdapter? activeAdapter = this.adapter;
        if (!this.started || activeConnection is null || activeAdapter is null)
        {
            throw new InvalidOperationException("The host has not been started.");
        }

        dotacp.protocol.ResumeSessionRequest request = new dotacp.protocol.ResumeSessionRequest
        {
            SessionId = sessionId,
            Cwd = options.Cwd,
            McpServers = DotAcpAgentHost.BuildMcpServers(options),
            Meta = DotAcpAgentHost.BuildMeta(options),
        };

        // As in StartSessionAsync: an update for the resumed session that arrives before it is registered is held.
        using IDisposable starting = activeAdapter.BeginSessionStart();
        dotacp.protocol.ResumeSessionResponse response;
        try
        {
            response = await activeConnection.ResumeSessionAsync(request, cancellationToken).ConfigureAwait(false);
        }
        catch (RemoteInvocationException ex) when (ex.ErrorCode == (int)dotacp.protocol.ErrorCode.ResourceNotFound)
        {
            throw new AgentSessionNotFoundException(sessionId, ex);
        }
        catch (RemoteInvocationException ex) when (ex.ErrorCode == (int)dotacp.protocol.ErrorCode.AuthenticationRequired)
        {
            throw new AgentAuthenticationRequiredException(this.Info.AuthMethods);
        }
        catch (RemoteInvocationException ex)
        {
            throw new AgentException($"session/resume failed: {ex.Message}", ex);
        }

        return await this.RegisterAndConfigureAsync(
            sessionId, activeConnection, activeAdapter, options, response.ConfigOptions, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Shared tail of <see cref="StartSessionAsync"/> and <see cref="ResumeSessionAsync"/>: builds
    /// the session, registers its sink BEFORE touching <c>session/set_config_option</c> (which can
    /// provoke a <c>session/update</c> carrying a <c>ConfigOptionUpdate</c>, and an unregistered
    /// session would drop it), then applies Model and, downstream of it, Effort.
    /// </summary>
    private async Task<IAgentSession> RegisterAndConfigureAsync(
        string sessionId,
        dotacp.client.Connection activeConnection,
        DotAcpClientAdapter activeAdapter,
        AgentSessionOptions options,
        dotacp.protocol.SessionConfigOption[]? initialConfigOptions,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<AgentModelOption> models = ModelConfigOptions.Read(initialConfigOptions);
        DotAcpAgentSession session = new DotAcpAgentSession(
            sessionId,
            activeConnection,
            options.PermissionHandler,
            id => activeAdapter.Unregister(id),
            this.logger,
            models,
            this.ledger,
            this.Info.SupportsDeleteSession,
            this.cancelGrace);

        activeAdapter.Register(session);

        dotacp.protocol.SessionConfigOption[]? currentConfigOptions = await this.ApplyModelAsync(
            activeConnection, sessionId, options.Model, initialConfigOptions, cancellationToken).ConfigureAwait(false);

        // Effort is downstream of the model: the adapter rebuilds "thought_level" on every model
        // switch, so both the advertised catalog and any resolution must use the snapshot true
        // AFTER the model switch, never the pre-switch response.
        session.SetEffortLevels(EffortConfigOptions.Read(currentConfigOptions));
        string? currentModel = ModelConfigOptions.CurrentValue(currentConfigOptions);

        currentConfigOptions = await this.ApplyEffortAsync(activeConnection, sessionId, options.Effort, currentConfigOptions, cancellationToken).ConfigureAwait(false);

        // Read back after each apply, like the mode below, so these are the EFFECTIVE values when the
        // adapter clamped a request. Left unfiltered: the "default" effort sentinel is the app's to interpret.
        session.SetCurrentRuntime(currentModel, EffortConfigOptions.CurrentValue(currentConfigOptions));

        // Mode is last: the adapter can change it as a side effect of a model switch (it falls "auto"
        // back to "acceptEdits" on a model that does not support it), so a request is judged against
        // the model the session will actually run. Applied and then read back, because the adapter
        // may clamp what it was asked for.
        session.SetModeOptions(ModeConfigOptions.Read(currentConfigOptions));
        session.SetCurrentMode(await this.ApplyModeAsync(activeConnection, sessionId, options.Mode, currentConfigOptions, cancellationToken).ConfigureAwait(false));

        return session;
    }

    /// <summary>Maps <see cref="AgentSessionOptions.ToolServer"/> to the wire's <c>mcpServers</c> array; empty when there is none.</summary>
    private static dotacp.protocol.McpServer[] BuildMcpServers(AgentSessionOptions options)
    {
        return options.ToolServer is null
            ? []
            : [
                new dotacp.protocol.McpServerHttp
                {
                    Name = options.ToolServer.Name,
                    Url = options.ToolServer.Uri.ToString(),
                    Headers = DotAcpAgentHost.MapHeaders(options.ToolServer.Headers),
                },
            ];
    }

    /// <summary>
    /// Builds the <c>_meta</c> payload shared by <c>session/new</c> and <c>session/resume</c>: the
    /// caller's own <see cref="AgentSessionOptions.Meta"/> entries first, copied rather than
    /// aliased - this method must not mutate the caller's dictionary - then
    /// <see cref="AgentSessionOptions.SystemPrompt"/>'s own <c>systemPrompt</c> key set last, so it
    /// always wins over a same-named entry the caller supplied (RS §6.4 A-4). Null when there is
    /// nothing to send.
    /// </summary>
    private static Dictionary<string, object>? BuildMeta(AgentSessionOptions options)
    {
        if (options.Meta is not { Count: > 0 } && options.SystemPrompt is null)
        {
            return null;
        }

        Dictionary<string, object> meta = options.Meta is { Count: > 0 } supplied
            ? new Dictionary<string, object>(supplied, StringComparer.Ordinal)
            : new Dictionary<string, object>(StringComparer.Ordinal);

        if (options.SystemPrompt is not null)
        {
            object payload = options.SystemPrompt.Mode == SystemPromptMode.Replace
                ? options.SystemPrompt.Text
                : new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["append"] = options.SystemPrompt.Text,
                };

            meta["systemPrompt"] = payload;
        }

        return meta;
    }

    /// <summary>
    /// Resolves and applies <paramref name="model"/>, if one was requested, and returns the
    /// configOptions snapshot true of the session afterwards - the snapshot
    /// <see cref="DotAcpAgentSession.EffortLevels"/> and a subsequent effort resolution must read,
    /// never the pre-switch one.
    /// </summary>
    /// <param name="activeConnection">The connection to send <c>session/set_config_option</c> on.</param>
    /// <param name="sessionId">The session id to apply the model to.</param>
    /// <param name="model">The requested model id, or null to do nothing.</param>
    /// <param name="newSessionConfigOptions">The configOptions snapshot from the <c>session/new</c> response.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>
    /// The successful set's <c>ConfigOptions</c> when it carried any; <paramref name="newSessionConfigOptions"/>
    /// on every other path (no model requested, not in the catalog, the adapter rejected the set, or
    /// its answer carried no options). Like <see cref="ApplyEffortAsync"/>, an answer without options
    /// is not read as "the new model advertises none": handing the next step a null snapshot made
    /// effort log "not in catalog" and skip a level the adapter does offer.
    /// </returns>
    private async Task<dotacp.protocol.SessionConfigOption[]?> ApplyModelAsync(
        dotacp.client.Connection activeConnection,
        string sessionId,
        string? model,
        dotacp.protocol.SessionConfigOption[]? newSessionConfigOptions,
        CancellationToken cancellationToken)
    {
        if (model is null)
        {
            return newSessionConfigOptions;
        }

        if (!ModelConfigOptions.TryResolve(newSessionConfigOptions, model, out dotacp.protocol.SessionConfigId configId, out dotacp.protocol.SessionConfigValueId value))
        {
            // A stale stored model must not brick a session: warn and continue on the agent's
            // default rather than throwing.
            DotAcpAgentHost.LogModelNotInCatalog(this.logger, model);
            return newSessionConfigOptions;
        }

        try
        {
            dotacp.protocol.SessionConfigOption[]? setOptions = await DotAcpAgentHost.SetSelectAsync(
                activeConnection, sessionId, configId, value, cancellationToken).ConfigureAwait(false);

            return setOptions ?? newSessionConfigOptions;
        }
        catch (RemoteInvocationException ex)
        {
            DotAcpAgentHost.LogModelConfigFailed(this.logger, model, ex.Message);
            return newSessionConfigOptions;
        }
    }

    /// <summary>
    /// Sends <c>session/set_config_option</c> for one select option and returns the options the
    /// response carries. Each caller keeps its own catch and log, because the warnings differ, and
    /// falls back to its own previous snapshot when the response carries none.
    /// </summary>
    /// <param name="activeConnection">The connection to send the request on.</param>
    /// <param name="sessionId">The session id the option belongs to.</param>
    /// <param name="configId">The adapter-defined id of the option to set.</param>
    /// <param name="value">The value to select.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The response's <c>ConfigOptions</c>, or null when the adapter sent none.</returns>
    /// <exception cref="RemoteInvocationException">The adapter rejected the set.</exception>
    private static async Task<dotacp.protocol.SessionConfigOption[]?> SetSelectAsync(
        dotacp.client.Connection activeConnection,
        string sessionId,
        dotacp.protocol.SessionConfigId configId,
        dotacp.protocol.SessionConfigValueId value,
        CancellationToken cancellationToken)
    {
        dotacp.protocol.SetSessionConfigOptionResponse setResponse = await activeConnection.SetSessionConfigOptionAsync(
            new dotacp.protocol.SetSessionConfigOptionRequest
            {
                SessionId = sessionId,
                ConfigId = configId,
                Type = "select",
                Value = value,
            },
            cancellationToken).ConfigureAwait(false);

        return setResponse.ConfigOptions;
    }

    /// <summary>
    /// Resolves and applies <paramref name="effort"/>, if one was requested, against
    /// <paramref name="configOptions"/> - the POST-model-switch snapshot <see cref="ApplyModelAsync"/>
    /// returned. Mirrors <see cref="ApplyModelAsync"/>'s resolve-then-set-then-warn shape; a
    /// rejected or unmatched effort is a warning, never an exception.
    /// </summary>
    /// <param name="activeConnection">The connection to send <c>session/set_config_option</c> on.</param>
    /// <param name="sessionId">The session id to apply the effort to.</param>
    /// <param name="effort">The requested effort id, or null to do nothing.</param>
    /// <param name="configOptions">The configOptions snapshot to resolve <paramref name="effort"/> against.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>
    /// The successful set's <c>ConfigOptions</c> when it carried any, so the mode that follows reads a
    /// snapshot true after this call; <paramref name="configOptions"/> on every other path, including a
    /// response with none. Unlike a model switch, setting an effort cannot change which modes exist, so
    /// an answer without options is no evidence that the earlier ones are gone.
    /// </returns>
    private async Task<dotacp.protocol.SessionConfigOption[]?> ApplyEffortAsync(
        dotacp.client.Connection activeConnection,
        string sessionId,
        string? effort,
        dotacp.protocol.SessionConfigOption[]? configOptions,
        CancellationToken cancellationToken)
    {
        if (effort is null)
        {
            return configOptions;
        }

        if (!EffortConfigOptions.TryResolve(configOptions, effort, out dotacp.protocol.SessionConfigId configId, out dotacp.protocol.SessionConfigValueId value))
        {
            DotAcpAgentHost.LogEffortNotInCatalog(this.logger, effort);
            return configOptions;
        }

        try
        {
            dotacp.protocol.SessionConfigOption[]? setOptions = await DotAcpAgentHost.SetSelectAsync(
                activeConnection, sessionId, configId, value, cancellationToken).ConfigureAwait(false);

            return setOptions ?? configOptions;
        }
        catch (RemoteInvocationException ex)
        {
            DotAcpAgentHost.LogEffortConfigFailed(this.logger, effort, ex.Message);
            return configOptions;
        }
    }

    /// <summary>
    /// Resolves and applies <paramref name="mode"/>, if one was requested, against
    /// <paramref name="configOptions"/> - the snapshot after Model and Effort - and reads the answer
    /// back. A mode that matches nothing, or an adapter that advertises none, is a warning, never an
    /// exception. A mode the adapter already reports as current is not sent again, which is the normal
    /// resume case when the adapter kept it. A response whose mode differs from the request is a clamp,
    /// and is logged with both values.
    /// </summary>
    /// <param name="activeConnection">The connection to send <c>session/set_config_option</c> on.</param>
    /// <param name="sessionId">The session id to apply the mode to.</param>
    /// <param name="mode">The requested mode id, or null to do nothing.</param>
    /// <param name="configOptions">The configOptions snapshot to resolve <paramref name="mode"/> against.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>
    /// The mode id the session now runs in: the one the successful set's response reports, otherwise the
    /// one <paramref name="configOptions"/> reported before. When a response carries no mode option the
    /// request cannot be verified, so it is reported as applied and not treated as a clamp. Null when
    /// the adapter advertises no mode option at all.
    /// </returns>
    private async Task<string?> ApplyModeAsync(
        dotacp.client.Connection activeConnection,
        string sessionId,
        string? mode,
        dotacp.protocol.SessionConfigOption[]? configOptions,
        CancellationToken cancellationToken)
    {
        string? before = ModeConfigOptions.CurrentValue(configOptions);
        if (mode is null)
        {
            return before;
        }

        if (!ModeConfigOptions.TryResolve(configOptions, mode, out dotacp.protocol.SessionConfigId configId, out dotacp.protocol.SessionConfigValueId value))
        {
            DotAcpAgentHost.LogModeNotInCatalog(this.logger, mode);
            return before;
        }

        if (string.Equals(before, mode, StringComparison.Ordinal))
        {
            return before;
        }

        try
        {
            dotacp.protocol.SessionConfigOption[]? setOptions = await DotAcpAgentHost.SetSelectAsync(
                activeConnection, sessionId, configId, value, cancellationToken).ConfigureAwait(false);

            string? effective = ModeConfigOptions.CurrentValue(setOptions);
            if (effective is null)
            {
                // No mode option came back: the request cannot be verified, so report it as applied.
                return mode;
            }

            if (!string.Equals(effective, mode, StringComparison.Ordinal))
            {
                DotAcpAgentHost.LogModeClamped(this.logger, mode, effective);
            }

            return effective;
        }
        catch (RemoteInvocationException ex)
        {
            DotAcpAgentHost.LogModeConfigFailed(this.logger, mode, ex.Message);
            return before;
        }
    }

    public async ValueTask DisposeAsync()
    {
        lock (this.gate)
        {
            if (this.disposed)
            {
                return;
            }

            this.disposed = true;
        }

        DotAcpClientAdapter? activeAdapter = this.adapter;
        dotacp.client.Connection? activeConnection = this.connection;
        IAgentProcess? activeProcess = this.process;

        if (activeAdapter is not null && activeConnection is not null)
        {
            activeAdapter.OnDisconnected(activeConnection);
        }

        // Ends every elicitation request still waiting for the Human, so no handler outlives the host.
        activeAdapter?.Dispose();

        activeConnection?.Dispose();

        if (activeProcess is not null)
        {
            // Disposing the connection leaves the agent's stdin open; closing it is the agent's
            // cue to exit, so the grace period below is spent only on an agent that ignores it.
            activeProcess.StandardInput.Dispose();
            // The delay carries a token so an agent that exits promptly does not leave the timer running.
            using CancellationTokenSource graceTimer = new();
            await Task.WhenAny(activeProcess.Exited, Task.Delay(TimeSpan.FromSeconds(3), graceTimer.Token)).ConfigureAwait(false);
            await graceTimer.CancelAsync().ConfigureAwait(false);

            if (!activeProcess.Exited.IsCompleted)
            {
                activeProcess.Kill();
            }

            this.rewriteStream?.Dispose();
            activeProcess.Dispose();
        }
    }

    // With no headers, this returns [] - the byte-for-byte shape the wire already sends today.
    private static dotacp.protocol.HttpHeader[] MapHeaders(IReadOnlyDictionary<string, string> headers)
    {
        if (headers.Count == 0)
        {
            return [];
        }

        dotacp.protocol.HttpHeader[] mapped = new dotacp.protocol.HttpHeader[headers.Count];
        int index = 0;
        foreach (KeyValuePair<string, string> header in headers)
        {
            mapped[index] = new dotacp.protocol.HttpHeader { Name = header.Key, Value = header.Value };
            index++;
        }

        return mapped;
    }

    /// <summary>
    /// Maps the stable <c>promptCapabilities</c> an agent advertised. An absent object is
    /// <see cref="AgentPromptCapabilities.None"/>: ACP reads an omitted capability as unsupported.
    /// </summary>
    /// <param name="capabilities">The advertised object, or null when the agent said nothing.</param>
    /// <returns>What a prompt may carry; never null.</returns>
    private static AgentPromptCapabilities MapPromptCapabilities(dotacp.protocol.PromptCapabilities? capabilities)
    {
        if (capabilities is null)
        {
            return AgentPromptCapabilities.None;
        }

        return new AgentPromptCapabilities(capabilities.Image, capabilities.EmbeddedContext);
    }

    private static IReadOnlyList<AuthMethodInfo> MapAuthMethods(dotacp.protocol.AuthMethod[]? authMethods)
    {
        if (authMethods is null || authMethods.Length == 0)
        {
            return Array.Empty<AuthMethodInfo>();
        }

        List<AuthMethodInfo> mapped = new List<AuthMethodInfo>();
        foreach (dotacp.protocol.AuthMethod method in authMethods)
        {
            if (method is dotacp.protocol.AuthMethodAgent agentMethod)
            {
#pragma warning disable HAA0601 // The protocol id is a struct with an implicit conversion to string: a method call, not a boxing conversion.
                mapped.Add(new AuthMethodInfo((string)agentMethod.Id, agentMethod.Name, agentMethod.Description));
#pragma warning restore HAA0601
            }
        }

        return mapped;
    }

    private async Task WatchForDisconnectAsync(DotAcpClientAdapter clientAdapter, dotacp.client.Connection watchedConnection, IAgentProcess watchedProcess)
    {
        await Task.WhenAny(watchedConnection.Completion, watchedProcess.Exited).ConfigureAwait(false);

        clientAdapter.OnDisconnected(watchedConnection);

        // DisposeAsync sets the flag before it closes anything, so a connection it ended is never read as a fault.
        bool closedByThisHost;
        lock (this.gate)
        {
            closedByThisHost = this.disposed;
        }

        if (closedByThisHost)
        {
            DotAcpAgentHost.LogAgentClosed(this.logger);
        }
        else
        {
            DotAcpAgentHost.LogAgentDisconnected(this.logger);
        }
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "The agent process was closed by this host.")]
    private static partial void LogAgentClosed(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The agent process disconnected.")]
    private static partial void LogAgentDisconnected(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Requested model '{Model}' is not in the agent's advertised model catalog; continuing on the agent's default.")]
    private static partial void LogModelNotInCatalog(ILogger logger, string model);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to set model '{Model}' via session/set_config_option; continuing on the agent's default. {Reason}")]
    private static partial void LogModelConfigFailed(ILogger logger, string model, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Requested effort '{Effort}' is not in the agent's advertised effort catalog for the current model; continuing on the model's default.")]
    private static partial void LogEffortNotInCatalog(ILogger logger, string effort);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to set effort '{Effort}' via session/set_config_option; continuing on the model's default. {Reason}")]
    private static partial void LogEffortConfigFailed(ILogger logger, string effort, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Requested mode '{Mode}' is not in the agent's advertised mode catalog; continuing in the agent's own mode.")]
    private static partial void LogModeNotInCatalog(ILogger logger, string mode);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to set mode '{Mode}' via session/set_config_option; continuing in the agent's own mode. {Reason}")]
    private static partial void LogModeConfigFailed(ILogger logger, string mode, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The agent did not apply requested mode '{Requested}'; the session runs in '{Effective}'.")]
    private static partial void LogModeClamped(ILogger logger, string requested, string effective);
}