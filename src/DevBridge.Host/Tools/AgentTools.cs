using DevBridge.Host.Agents;
using DevBridge.Host.Repositories;
using ModelContextProtocol.Server;
using System.ComponentModel;

namespace DevBridge.Host.Tools;

[McpServerToolType]
public sealed class AgentTools(RepoRegistry repos, AgentJobRegistry jobs)
{
    [McpServerTool(Name = "agent_start", Title = "Start Codex or Claude", ReadOnly = false, Destructive = true, Idempotent = false, OpenWorld = true, UseStructuredContent = true)]
    [Description("Use this when you want Codex or Claude Code to inspect or modify one configured local repository. workspace_write may change files and is only admitted for repositories configured with AllowWrites=true.")]
    public AgentJobSnapshot Start(
        [Description("Configured repository logical name.")] string repository,
        [Description("Agent: codex or claude.")] string agent,
        [Description("Mode: read_only or workspace_write.")] string mode,
        [Description("Complete task prompt for the coding agent.")] string prompt)
    {
        var kind = agent.Trim().ToLowerInvariant() switch
        {
            "codex" => AgentKind.Codex,
            "claude" => AgentKind.Claude,
            _ => throw new ArgumentException("Agent must be 'codex' or 'claude'.", nameof(agent))
        };
        var agentMode = mode.Trim().ToLowerInvariant() switch
        {
            "read_only" => AgentMode.ReadOnly,
            "workspace_write" => AgentMode.WorkspaceWrite,
            _ => throw new ArgumentException("Mode must be 'read_only' or 'workspace_write'.", nameof(mode))
        };
        return jobs.Start(repos.Get(repository), kind, agentMode, prompt);
    }

    [McpServerTool(Name = "agent_get", Title = "Get agent job", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("Use this when you need the current state, exit code and bounded output of a previously started Codex or Claude job.")]
    public AgentJobSnapshot Get([Description("Agent job id returned by agent_start.")] string jobId)
        => jobs.Get(jobId);

    [McpServerTool(Name = "agent_cancel", Title = "Cancel agent job", ReadOnly = false, Destructive = false, Idempotent = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("Use this when you need to cancel a queued or running Codex or Claude job. Cancellation terminates the local process tree on the bridge host.")]
    public AgentJobSnapshot Cancel([Description("Agent job id returned by agent_start.")] string jobId)
        => jobs.Cancel(jobId);
}
