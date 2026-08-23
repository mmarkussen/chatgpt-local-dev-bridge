using DevBridge.Host.Repositories;

namespace DevBridge.Host.Agents;

public sealed class CodexCliAdapter(ProcessRunner processRunner) : IAgentAdapter
{
    public AgentKind Kind => AgentKind.Codex;

    public Task<AgentExecutionResult> RunAsync(
        RepoDescriptor repo,
        string prompt,
        AgentMode mode,
        TimeSpan timeout,
        int maxOutputChars,
        CancellationToken cancellationToken)
    {
        var sandbox = mode == AgentMode.ReadOnly ? "read-only" : "workspace-write";
        var args = new List<string>
        {
            "exec",
            "--ephemeral",
            "--json",
            "--color", "never",
            "--sandbox", sandbox,
            prompt
        };

        return processRunner.RunAsync("codex", args, repo.RootPath, timeout, maxOutputChars, cancellationToken);
    }
}
