using DevBridge.Host.Options;
using Microsoft.Extensions.Options;

namespace DevBridge.Host.Repositories;

public sealed record RepoDescriptor(string Name, string RootPath, bool AllowWrites, IReadOnlyList<string> DeniedPrefixes,
    string GitHubRepository = "", string DrivePromptRoot = "", string DriveReportRoot = "");
public sealed record RepoSummary(string Name, string RootPath, bool AllowWrites, string GitHubRepository, bool HasDrivePrompts, bool HasDriveReports);

public sealed class RepoRegistry
{
    private readonly IOptionsMonitor<DevBridgeOptions> _options;

    public RepoRegistry(IOptionsMonitor<DevBridgeOptions> options) => _options = options;

    public IReadOnlyList<RepoSummary> List()
        => Materialize().Values
            .OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .Select(x => new RepoSummary(x.Name, x.RootPath, x.AllowWrites, x.GitHubRepository,
                !string.IsNullOrWhiteSpace(x.DrivePromptRoot), !string.IsNullOrWhiteSpace(x.DriveReportRoot)))
            .ToArray();

    public RepoDescriptor Get(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Repository name is required.", nameof(name));

        var repos = Materialize();
        if (!repos.TryGetValue(name.Trim(), out var repo))
            throw new KeyNotFoundException($"Repository '{name}' is not configured.");

        return repo;
    }

    private Dictionary<string, RepoDescriptor> Materialize()
    {
        var result = new Dictionary<string, RepoDescriptor>(StringComparer.OrdinalIgnoreCase);
        foreach (var configured in _options.CurrentValue.Repositories)
        {
            if (string.IsNullOrWhiteSpace(configured.Name) || string.IsNullOrWhiteSpace(configured.Path))
                throw new InvalidOperationException("Every configured repository requires Name and Path.");

            var root = Path.GetFullPath(configured.Path.Trim());
            if (!Directory.Exists(root))
                throw new DirectoryNotFoundException($"Configured repository path does not exist: {root}");

            if (!Directory.Exists(Path.Combine(root, ".git")) && !File.Exists(Path.Combine(root, ".git")))
                throw new InvalidOperationException($"Configured path is not a Git worktree: {root}");

            var repo = new RepoDescriptor(
                configured.Name.Trim(),
                root,
                configured.AllowWrites,
                configured.DeniedPrefixes.Select(NormalizePrefix).Distinct(StringComparer.OrdinalIgnoreCase).ToArray(),
                configured.GitHubRepository.Trim(), configured.DrivePromptRoot.Trim(), configured.DriveReportRoot.Trim());

            if (!result.TryAdd(repo.Name, repo))
                throw new InvalidOperationException($"Duplicate repository name '{repo.Name}'.");
        }

        return result;
    }

    private static string NormalizePrefix(string value)
        => value.Trim().Replace('\\', '/').TrimStart('/');
}
