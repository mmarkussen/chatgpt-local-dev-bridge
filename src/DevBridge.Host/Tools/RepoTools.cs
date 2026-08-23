using DevBridge.Host.Repositories;
using ModelContextProtocol.Server;
using System.ComponentModel;

namespace DevBridge.Host.Tools;

[McpServerToolType]
public sealed class RepoTools(RepoRegistry repos, RepoFileService files, GitService git)
{
    [McpServerTool(Name = "bridge_info", Title = "Bridge information", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("Use this when you need the bridge version and configured repository count before using local development tools.")]
    public object BridgeInfo() => new
    {
        name = "chatgpt-local-dev-bridge",
        version = "0.1.0",
        repositoryCount = repos.List().Count,
        arbitraryShellExposed = false
    };

    [McpServerTool(Name = "repos_list", Title = "List local repositories", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("Use this when you need to discover the allowlisted local Git repositories available through DevBridge.")]
    public IReadOnlyList<RepoSummary> ListRepositories() => repos.List();

    [McpServerTool(Name = "repo_status", Title = "Read Git status", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("Use this when you need the current branch and working-tree/index status of one configured local repository.")]
    public async Task<CommandTextResult> Status(
        [Description("Configured repository logical name.")] string repository,
        CancellationToken cancellationToken)
        => await git.StatusAsync(repos.Get(repository), cancellationToken);

    [McpServerTool(Name = "repo_diff", Title = "Read Git diff", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("Use this when you need the current unstaged or staged diff of one configured local repository.")]
    public async Task<CommandTextResult> Diff(
        [Description("Configured repository logical name.")] string repository,
        [Description("True for the staged/index diff; false for the unstaged worktree diff.")] bool staged,
        CancellationToken cancellationToken)
        => await git.DiffAsync(repos.Get(repository), staged, cancellationToken);

    [McpServerTool(Name = "repo_log", Title = "Read Git history", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("Use this when you need recent commit hashes, timestamps and subjects from one configured local repository.")]
    public async Task<CommandTextResult> Log(
        [Description("Configured repository logical name.")] string repository,
        [Description("Number of commits to return, 1-100.")] int count,
        CancellationToken cancellationToken)
        => await git.LogAsync(repos.Get(repository), count, cancellationToken);

    [McpServerTool(Name = "repo_tree", Title = "List repository tree", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("Use this when you need a bounded directory/file listing inside one configured local repository.")]
    public TreeResult Tree(
        [Description("Configured repository logical name.")] string repository,
        [Description("Repository-relative directory; use an empty string for the repository root.")] string path,
        [Description("Recursive depth from 0 through 6.")] int maxDepth,
        [Description("Maximum returned entries from 1 through 2000.")] int maxEntries)
        => files.Tree(repos.Get(repository), path, maxDepth, maxEntries);

    [McpServerTool(Name = "repo_read", Title = "Read repository file", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("Use this when you need a bounded line range from a text file inside one configured local repository.")]
    public async Task<FileReadResult> Read(
        [Description("Configured repository logical name.")] string repository,
        [Description("Repository-relative file path.")] string path,
        [Description("First 1-based line number.")] int startLine,
        [Description("Last 1-based line number, inclusive.")] int endLine,
        CancellationToken cancellationToken)
        => await files.ReadAsync(repos.Get(repository), path, startLine, endLine, cancellationToken);

    [McpServerTool(Name = "repo_search", Title = "Search tracked repository text", ReadOnly = true, Destructive = false, Idempotent = true, OpenWorld = false, UseStructuredContent = true)]
    [Description("Use this when you need a literal text search across tracked non-binary files in one configured Git repository.")]
    public async Task<CommandTextResult> Search(
        [Description("Configured repository logical name.")] string repository,
        [Description("Literal search text, 1-256 characters.")] string query,
        CancellationToken cancellationToken)
        => await git.SearchAsync(repos.Get(repository), query, cancellationToken);
}
