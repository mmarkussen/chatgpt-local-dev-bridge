using DevBridge.Host.Repositories;

namespace DevBridge.Host.Agents;

public sealed class ClaudeCodeCliAdapter(ProcessRunner processRunner) : IAgentAdapter
{
    public AgentKind Kind => AgentKind.Claude;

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
        var permissionMode = mode == AgentMode.ReadOnly ? "dontAsk" : "acceptEdits";
        var args = new List<string>
        {
            "-p",
            prompt,
            "--output-format", "json",
            "--permission-mode", permissionMode,
            "--max-turns", "30"
        };
        if (mode == AgentMode.ReadOnly)
        {
            args.AddRange(["--tools", "Read,Glob,Grep", "--allowedTools", "Read,Glob,Grep",
                "--disallowedTools", "Bash,Edit,Write,NotebookEdit,Agent,Task,mcp__*",
                "--strict-mcp-config", "--mcp-config", "{\"mcpServers\":{}}", "--setting-sources", "",
                "--settings", "{\"disableAllHooks\":true,\"autoMemoryEnabled\":false,\"fallbackModel\":[],\"switchModelsOnFlag\":false}",
                "--no-session-persistence"]);
        }
        if (!string.IsNullOrWhiteSpace(model)) args.AddRange(["--model", model]);
        if (!string.IsNullOrWhiteSpace(effort)) args.AddRange(["--effort", effort]);

        return processRunner.RunAsync("claude", args, repo.RootPath, timeout, maxOutputChars, cancellationToken, onOutput);
    }
}
