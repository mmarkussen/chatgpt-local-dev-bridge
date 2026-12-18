using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using DevBridge.Host.Agents;
using DevBridge.Host.Repositories;

namespace DevBridge.Host.Desktop;

public sealed record DesktopPromptPreview(string Source, string Sha256, string Content);

public sealed class DesktopSources(ProcessRunner runner)
{
    public DesktopPromptPreview ReadDrive(RepoDescriptor repo, string filename)
    {
        if (string.IsNullOrWhiteSpace(repo.DrivePromptRoot))
            throw new InvalidOperationException("No Drive-sync prompt root is configured for this repository.");
        if (string.IsNullOrWhiteSpace(filename) || filename != Path.GetFileName(filename) ||
            filename.Contains('/') || filename.Contains('\\') || !filename.EndsWith(".md", StringComparison.OrdinalIgnoreCase) ||
            filename.Length > 120 || filename is "." or "..")
            throw new ArgumentException("A single Markdown filename within the configured prompt inbox is required.");

        var root = Path.GetFullPath(repo.DrivePromptRoot);
        if (!Directory.Exists(root)) throw new DirectoryNotFoundException("Drive-sync prompt folder unavailable.");
        RejectReparse(root);
        var file = Path.Combine(root, filename);
        RejectReparse(file);
        if (!File.Exists(file) || new FileInfo(file).Length > 65_536) throw new InvalidOperationException("Prompt missing or larger than 64 KiB.");
        var data = File.ReadAllBytes(file);
        var text = new UTF8Encoding(false, true).GetString(data);
        return new("drive:" + repo.Name + "/" + filename, Convert.ToHexStringLower(SHA256.HashData(data)), text);
    }

    public async Task<DesktopPromptPreview> ReadIssueAsync(RepoDescriptor repo, int issue, CancellationToken ct)
    {
        if (issue <= 0 || issue > 1_000_000_000)
            throw new ArgumentException("Invalid Issue number.");
        if (!Regex.IsMatch(repo.GitHubRepository, @"^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$"))
            throw new InvalidOperationException("A pinned GitHub owner/repository must be configured.");

        // gh uses existing local user authentication. The Issue body is DATA, never authority.
        var result = await runner.RunAsync("gh",
            ["issue", "view", issue.ToString(System.Globalization.CultureInfo.InvariantCulture),
             "--repo", repo.GitHubRepository, "--json", "title,body,url,state"],
            repo.RootPath, TimeSpan.FromSeconds(20), 70_000, ct);
        if (result.ExitCode != 0 || result.TimedOut || result.StdOut.Contains("[output truncated by DevBridge]"))
            throw new InvalidOperationException("Authenticated GitHub Issue lookup failed or exceeded its bound.");
        using var document = JsonDocument.Parse(result.StdOut);
        var body = document.RootElement.GetProperty("body").GetString() ?? "";
        var title = document.RootElement.GetProperty("title").GetString() ?? "";
        var url = document.RootElement.GetProperty("url").GetString() ?? "";
        if (Encoding.UTF8.GetByteCount(body) > 65_536)
            throw new InvalidOperationException("GitHub Issue prompt exceeds 64 KiB.");
        var content = "# " + title + "\n\n" + body;
        return new(url, Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(content))), content);
    }

    internal static void RejectReparse(string path)
    {
        if (!Path.IsPathFullyQualified(path)) throw new ArgumentException("Absolute configured path required.");
        var current = Path.GetFullPath(path);
        while (Directory.Exists(current) || File.Exists(current))
        {
            if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                throw new UnauthorizedAccessException("Reparse and junction paths are not supported.");
            var parent = Path.GetDirectoryName(current);
            if (string.IsNullOrEmpty(parent) || parent == current) break;
            current = parent;
        }
    }
}
