using DevBridge.Host.Repositories;

namespace DevBridge.Host.Agents;

public interface IAgentAdapter
{
    AgentKind Kind { get; }
    Task<AgentExecutionResult> RunAsync(
        RepoDescriptor repo,
        string prompt,
        AgentMode mode,
        string? model,
        string? effort,
        TimeSpan timeout,
        int maxOutputChars,
        CancellationToken cancellationToken,
        Action<string, bool>? onOutput = null);
}
