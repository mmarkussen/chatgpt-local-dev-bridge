using DevBridge.Host.Options;
using DevBridge.Host.Security;
using Microsoft.Extensions.Options;
using System.Text;

namespace DevBridge.Host.Repositories;

public sealed record FileReadResult(string Repository, string Path, int StartLine, int EndLine, bool Truncated, string Content);
public sealed record TreeResult(string Repository, string Path, IReadOnlyList<string> Entries, bool Truncated);

public sealed class RepoFileService(PathGuard pathGuard, IOptionsMonitor<DevBridgeOptions> options)
{
    public async Task<FileReadResult> ReadAsync(
        RepoDescriptor repo,
        string relativePath,
        int startLine,
        int endLine,
        CancellationToken cancellationToken)
    {
        if (startLine < 1 || endLine < startLine || endLine - startLine > 2_000)
            throw new ArgumentOutOfRangeException(nameof(startLine), "Line range must be positive and at most 2001 lines.");

        var fullPath = pathGuard.ResolveReadableFile(repo, relativePath);
        var fileInfo = new FileInfo(fullPath);
        if (fileInfo.Length > options.CurrentValue.MaxFileBytes)
            throw new InvalidOperationException($"File is larger than configured MaxFileBytes ({options.CurrentValue.MaxFileBytes}).");

        var selected = new StringBuilder();
        var current = 0;
        var actualEnd = startLine - 1;
        var truncated = false;

        using var stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream, detectEncodingFromByteOrderMarks: true);
        while (await reader.ReadLineAsync(cancellationToken) is { } line)
        {
            current++;
            if (current < startLine)
                continue;
            if (current > endLine)
            {
                truncated = true;
                break;
            }
            selected.AppendLine(line);
            actualEnd = current;
        }

        return new FileReadResult(repo.Name, relativePath.Replace('\\', '/'), startLine, actualEnd, truncated, selected.ToString());
    }

    public TreeResult Tree(RepoDescriptor repo, string relativePath, int maxDepth, int maxEntries)
    {
        if (maxDepth is < 0 or > 6)
            throw new ArgumentOutOfRangeException(nameof(maxDepth));
        if (maxEntries is < 1 or > 2_000)
            throw new ArgumentOutOfRangeException(nameof(maxEntries));

        var root = pathGuard.ResolveDirectory(repo, relativePath);
        var entries = new List<string>();
        var truncated = false;

        Walk(root, 0);
        return new TreeResult(repo.Name, relativePath.Replace('\\', '/'), entries, truncated);

        void Walk(string directory, int depth)
        {
            if (truncated || depth > maxDepth)
                return;

            foreach (var entry in Directory.EnumerateFileSystemEntries(directory).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
            {
                if (pathGuard.IsDenied(repo, entry))
                    continue;
                if ((File.GetAttributes(entry) & FileAttributes.ReparsePoint) != 0)
                    continue;

                var relative = Path.GetRelativePath(repo.RootPath, entry).Replace('\\', '/');
                entries.Add(relative + (Directory.Exists(entry) ? "/" : string.Empty));
                if (entries.Count >= maxEntries)
                {
                    truncated = true;
                    return;
                }

                if (Directory.Exists(entry) && depth < maxDepth)
                    Walk(entry, depth + 1);
            }
        }
    }
}
