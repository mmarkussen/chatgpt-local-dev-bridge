using DevBridge.Host.Repositories;

namespace DevBridge.Host.Agents;

public sealed class ClaudeCodeCliAdapter(ProcessRunner processRunner) : IAgentAdapter
{
    public AgentKind Kind => AgentKind.Claude;

    public Task<AgentExecutionResult> RunAsync(
        RepoDescriptor repo,
        string prompt,
        AgentMode mode,
        TimeSpan timeout,
        int maxOutputChars,
        CancellationToken cancellationToken)
    {
        var permissionMode = mode == AgentMode.ReadOnly ? "plan" : "acceptEdits";
        var args = new List<string>
        {
            "-p",
            prompt,
            "--output-format", "json",
            "--permission-mode", permissionMode,
            "--max-turns", "30"
        };

        return processRunner.RunAsync("claude", args, repo.RootPath, timeout, maxOutputChars, cancellationToken);
    }
}
