using DevBridge.Host.Repositories;

namespace DevBridge.Host.Security;

public sealed class PathGuard
{
    public string ResolveReadableFile(RepoDescriptor repo, string relativePath)
    {
        var resolved = Resolve(repo, relativePath);
        if (!File.Exists(resolved))
            throw new FileNotFoundException("File does not exist inside the configured repository.", relativePath);
        RejectReparseTraversal(repo.RootPath, resolved);
        return resolved;
    }

    public string ResolveDirectory(RepoDescriptor repo, string relativePath)
    {
        var resolved = Resolve(repo, relativePath);
        if (!Directory.Exists(resolved))
            throw new DirectoryNotFoundException($"Directory does not exist inside repository: {relativePath}");
        RejectReparseTraversal(repo.RootPath, resolved);
        return resolved;
    }

    public bool IsDenied(RepoDescriptor repo, string absolutePath)
    {
        var relative = Path.GetRelativePath(repo.RootPath, absolutePath).Replace('\\', '/');
        return repo.DeniedPrefixes.Any(prefix =>
            relative.Equals(prefix.TrimEnd('/'), StringComparison.OrdinalIgnoreCase) ||
            relative.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
    }

    private string Resolve(RepoDescriptor repo, string relativePath)
    {
        relativePath ??= string.Empty;
        if (Path.IsPathRooted(relativePath))
            throw new InvalidOperationException("Absolute paths are not accepted by repository tools.");

        var root = Path.GetFullPath(repo.RootPath);
        var resolved = Path.GetFullPath(Path.Combine(root, relativePath));
        if (!IsInside(root, resolved))
            throw new InvalidOperationException("Path escapes the configured repository root.");
        if (IsDenied(repo, resolved))
            throw new UnauthorizedAccessException("Path is blocked by repository policy.");
        return resolved;
    }

    private static bool IsInside(string root, string candidate)
    {
        if (string.Equals(root, candidate, PathComparison))
            return true;
        var prefix = root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        return candidate.StartsWith(prefix, PathComparison);
    }

    private static void RejectReparseTraversal(string root, string target)
    {
        var relative = Path.GetRelativePath(root, target);
        var current = root;
        foreach (var part in relative.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries))
        {
            current = Path.Combine(current, part);
            if (!File.Exists(current) && !Directory.Exists(current))
                break;
            if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                throw new UnauthorizedAccessException("Repository tool path traverses a symlink/reparse point.");
        }
    }

    private static StringComparison PathComparison
        => OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
}
