namespace DevBridge.Host.Agents;

public enum AgentKind
{
    Codex,
    Claude
}

public enum AgentMode
{
    ReadOnly,
    WorkspaceWrite
}

public enum AgentJobState
{
    Queued,
    Running,
    Completed,
    Failed,
    Cancelled
}

public sealed record AgentExecutionResult(int ExitCode, string StdOut, string StdErr, bool TimedOut);

public sealed record AgentJobSnapshot(
    string Id,
    string Repository,
    string Agent,
    string Mode,
    string State,
    DateTimeOffset CreatedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? CompletedAt,
    int? ExitCode,
    bool TimedOut,
    string StdOut,
    string StdErr,
    string? Model = null,
    string? Effort = null);

public sealed record AgentJobDetail(AgentJobSnapshot Job, string Prompt);
