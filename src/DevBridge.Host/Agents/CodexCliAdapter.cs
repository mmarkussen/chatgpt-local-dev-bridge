using DevBridge.Host.Repositories;

namespace DevBridge.Host.Agents;

public sealed class CodexCliAdapter(ProcessRunner processRunner) : IAgentAdapter
{
    public AgentKind Kind => AgentKind.Codex;

    public Task<AgentExecutionResult> RunAsync(
        RepoDescriptor repo,
        string prompt,
        AgentMode mode,
        string? model,
        string? effort,
        TimeSpan timeout,
        int maxOutputChars,
        CancellationToken cancellationToken,
        Action<string, bool>? onOutput = null)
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

        if (!string.IsNullOrWhiteSpace(model)) args.InsertRange(1, ["--model", model]);
        if (!string.IsNullOrWhiteSpace(effort)) args.InsertRange(1, ["-c", "model_reasoning_effort=\"" + effort + "\""]);
        return processRunner.RunAsync("codex", args, repo.RootPath, timeout, maxOutputChars, cancellationToken, onOutput);
    }
}
