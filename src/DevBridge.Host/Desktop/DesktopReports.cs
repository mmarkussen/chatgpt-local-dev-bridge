using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using DevBridge.Host.Agents;
using DevBridge.Host.Repositories;

namespace DevBridge.Host.Desktop;

public sealed record DesktopReportResult(string Path, string Sha256, bool Published = false);

public sealed class DesktopReports(ProcessRunner runner)
{
    public DesktopReportResult Export(RepoDescriptor repo, AgentJobDetail detail)
    {
        var job = detail.Job;
        if (job.State is not ("completed" or "failed" or "cancelled"))
            throw new InvalidOperationException("Only terminal jobs can be exported.");
        if (string.IsNullOrWhiteSpace(repo.DriveReportRoot))
            throw new InvalidOperationException("A Drive-sync report root is not configured.");

        var root = Path.GetFullPath(repo.DriveReportRoot);
        if (!Directory.Exists(root)) throw new DirectoryNotFoundException("Drive-sync report root unavailable.");
        DesktopSources.RejectReparse(root);
        if (!Regex.IsMatch(job.Id, "^[a-f0-9]{32}$"))
            throw new InvalidOperationException("Invalid job identity.");

        var path = Path.Combine(root, "devbridge-" + job.Id + ".md");
        var content = BuildReport(detail);
        var bytes = new UTF8Encoding(false).GetBytes(content);
        if (bytes.Length > 500_000) throw new InvalidOperationException("Report exceeds bound.");
        var sha = Convert.ToHexStringLower(SHA256.HashData(bytes));
        DesktopSources.RejectReparse(path);
        if (File.Exists(path))
        {
            if (Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path))) != sha)
                throw new InvalidOperationException("An existing report differs; no overwrite.");
            return new(path, sha);
        }
        using (var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            file.Write(bytes);
            file.Flush(flushToDisk: true);
        }
        return new(path, sha);
    }

    public async Task<DesktopReportResult> PublishAsync(RepoDescriptor repo, AgentJobDetail detail, int issue, CancellationToken ct)
    {
        if (issue <= 0 || issue > 1_000_000_000)
            throw new ArgumentException("Invalid destination Issue number.");
        if (!Regex.IsMatch(repo.GitHubRepository, @"^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$"))
            throw new InvalidOperationException("A pinned GitHub owner/repository is required.");
        var report = Export(repo, detail);
        // Caller confirmation is mandatory at the desktop UI. No automatic external publication.
        var result = await runner.RunAsync("gh",
            ["issue", "comment", issue.ToString(System.Globalization.CultureInfo.InvariantCulture),
             "--repo", repo.GitHubRepository, "--body-file", report.Path],
            repo.RootPath, TimeSpan.FromSeconds(30), 2000, ct);
        if (result.ExitCode != 0 || result.TimedOut)
            throw new InvalidOperationException("GitHub report publication failed or is uncertain; inspect the Issue before retrying.");
        return report with { Published = true };
    }

    private static string BuildReport(AgentJobDetail detail)
    {
        var j = detail.Job;
        string fence(string s) => "~~~~text\n" + s.Replace("~~~~", "~ ~ ~ ~", StringComparison.Ordinal) + "\n~~~~\n";
        return "# DevBridge job " + j.Id + "\n\n" +
            "Repository: " + j.Repository + "\nAgent: " + j.Agent + "\nMode: " + j.Mode +
            "\nModel: " + (j.Model ?? "CLI default — unverified") + "\nEffort: " + (j.Effort ?? "CLI default") +
            "\nState: " + j.State + "\nCreated UTC: " + j.CreatedAt.ToString("O") +
            "\nStarted UTC: " + j.StartedAt?.ToString("O") + "\nCompleted UTC: " + j.CompletedAt?.ToString("O") +
            "\nExit: " + j.ExitCode + "\nTimed out: " + j.TimedOut +
            "\n\n## Original prompt\n\n" + fence(detail.Prompt) +
            "\n## Standard output (bounded)\n\n" + fence(j.StdOut) +
            "\n## Standard error (bounded)\n\n" + fence(j.StdErr) +
            "\n**Nonclaim:** output and model selection are not independently validated; review before sharing externally.\n";
    }
}
