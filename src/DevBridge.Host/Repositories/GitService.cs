using DevBridge.Host.Agents;
using DevBridge.Host.Options;
using Microsoft.Extensions.Options;

namespace DevBridge.Host.Repositories;

public sealed record CommandTextResult(int ExitCode, string StdOut, string StdErr, bool TimedOut);

public sealed class GitService(ProcessRunner processRunner, IOptionsMonitor<DevBridgeOptions> options)
{
    public async Task<CommandTextResult> StatusAsync(RepoDescriptor repo, CancellationToken cancellationToken)
        => await Run(repo, ["status", "--short", "--branch"], cancellationToken);

    public async Task<CommandTextResult> DiffAsync(RepoDescriptor repo, bool staged, CancellationToken cancellationToken)
    {
        var args = new List<string> { "diff", "--no-ext-diff", "--unified=3" };
        if (staged) args.Add("--cached");
        args.Add("--");
        args.Add(".");
        args.AddRange(DeniedPathSpecs(repo));
        return await Run(repo, args, cancellationToken);
    }

    public async Task<CommandTextResult> LogAsync(RepoDescriptor repo, int count, CancellationToken cancellationToken)
    {
        if (count is < 1 or > 100)
            throw new ArgumentOutOfRangeException(nameof(count));
        return await Run(repo,
            ["log", "-n", count.ToString(), "--date=iso-strict", "--pretty=format:%H%x09%ad%x09%s"],
            cancellationToken);
    }

    public async Task<CommandTextResult> SearchAsync(RepoDescriptor repo, string query, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(query) || query.Length > 256)
            throw new ArgumentException("Search query must contain 1-256 characters.", nameof(query));

        var args = new List<string> { "grep", "-n", "-I", "--full-name", "-F", "-e", query, "--", "." };
        args.AddRange(DeniedPathSpecs(repo));
        return await Run(repo, args, cancellationToken, acceptExitCode1: true);
    }

    private async Task<CommandTextResult> Run(
        RepoDescriptor repo,
        IReadOnlyList<string> gitArgs,
        CancellationToken cancellationToken,
        bool acceptExitCode1 = false)
    {
        var args = new List<string> { "-C", repo.RootPath };
        args.AddRange(gitArgs);
        var result = await processRunner.RunAsync(
            "git",
            args,
            repo.RootPath,
            TimeSpan.FromSeconds(30),
            options.CurrentValue.MaxOutputChars,
            cancellationToken);

        if (result.ExitCode != 0 && !(acceptExitCode1 && result.ExitCode == 1))
            return new CommandTextResult(result.ExitCode, result.StdOut, result.StdErr, result.TimedOut);

        return new CommandTextResult(result.ExitCode, result.StdOut, result.StdErr, result.TimedOut);
    }

    private static IEnumerable<string> DeniedPathSpecs(RepoDescriptor repo)
    {
        foreach (var raw in repo.DeniedPrefixes)
        {
            var prefix = raw.Replace('\\', '/').TrimStart('/');
            if (prefix.Length == 0)
                continue;

            if (prefix.EndsWith('/'))
                yield return $":(exclude){prefix}**";
            else
            {
                yield return $":(exclude){prefix}";
                yield return $":(exclude){prefix}/**";
            }
        }
    }
}
