using DevBridge.Host.Options;
using DevBridge.Host.Repositories;
using Microsoft.Extensions.Options;
using System.Collections.Concurrent;

namespace DevBridge.Host.Agents;

public sealed class AgentJobRegistry
{
    private readonly IReadOnlyDictionary<AgentKind, IAgentAdapter> _adapters;
    private readonly IOptionsMonitor<DevBridgeOptions> _options;
    private readonly ConcurrentDictionary<string, AgentJob> _jobs = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _repoLocks = new(StringComparer.OrdinalIgnoreCase);

    public AgentJobRegistry(IEnumerable<IAgentAdapter> adapters, IOptionsMonitor<DevBridgeOptions> options)
    {
        _adapters = adapters.ToDictionary(x => x.Kind);
        _options = options;
    }

    public AgentJobSnapshot Start(RepoDescriptor repo, AgentKind kind, AgentMode mode, string prompt)
    {
        if (string.IsNullOrWhiteSpace(prompt) || prompt.Length > 32_000)
            throw new ArgumentException("Prompt must contain 1-32000 characters.", nameof(prompt));
        if (mode == AgentMode.WorkspaceWrite && !repo.AllowWrites)
            throw new UnauthorizedAccessException($"Repository '{repo.Name}' is configured read-only.");
        if (!_adapters.TryGetValue(kind, out var adapter))
            throw new InvalidOperationException($"No adapter is registered for {kind}.");

        var job = new AgentJob(Guid.NewGuid().ToString("N"), repo, kind, mode);
        if (!_jobs.TryAdd(job.Id, job))
            throw new InvalidOperationException("Failed to allocate agent job id.");

        _ = RunJobAsync(job, adapter, prompt);
        return job.Snapshot();
    }

    public AgentJobSnapshot Get(string id)
        => _jobs.TryGetValue(id, out var job)
            ? job.Snapshot()
            : throw new KeyNotFoundException($"Agent job '{id}' was not found.");

    public AgentJobSnapshot Cancel(string id)
    {
        if (!_jobs.TryGetValue(id, out var job))
            throw new KeyNotFoundException($"Agent job '{id}' was not found.");
        job.Cancel();
        return job.Snapshot();
    }

    private async Task RunJobAsync(AgentJob job, IAgentAdapter adapter, string prompt)
    {
        var repoLock = _repoLocks.GetOrAdd(job.Repository.Name, _ => new SemaphoreSlim(1, 1));
        try
        {
            await repoLock.WaitAsync(job.CancellationToken);
            job.MarkRunning();
            var timeout = TimeSpan.FromMinutes(Math.Clamp(_options.CurrentValue.JobTimeoutMinutes, 1, 120));
            var result = await adapter.RunAsync(
                job.Repository,
                prompt,
                job.Mode,
                timeout,
                Math.Clamp(_options.CurrentValue.MaxOutputChars, 10_000, 2_000_000),
                job.CancellationToken);
            job.MarkCompleted(result);
        }
        catch (OperationCanceledException)
        {
            job.MarkCancelled();
        }
        catch (Exception ex)
        {
            job.MarkFailed(ex);
        }
        finally
        {
            if (job.StartedAt is not null)
                repoLock.Release();
        }
    }

    private sealed class AgentJob
    {
        private readonly object _gate = new();
        private readonly CancellationTokenSource _cts = new();
        private AgentJobState _state = AgentJobState.Queued;
        private AgentExecutionResult? _result;
        private string _failure = string.Empty;

        public AgentJob(string id, RepoDescriptor repository, AgentKind kind, AgentMode mode)
        {
            Id = id;
            Repository = repository;
            Kind = kind;
            Mode = mode;
            CreatedAt = DateTimeOffset.UtcNow;
        }

        public string Id { get; }
        public RepoDescriptor Repository { get; }
        public AgentKind Kind { get; }
        public AgentMode Mode { get; }
        public DateTimeOffset CreatedAt { get; }
        public DateTimeOffset? StartedAt { get; private set; }
        public DateTimeOffset? CompletedAt { get; private set; }
        public CancellationToken CancellationToken => _cts.Token;

        public void Cancel() => _cts.Cancel();

        public void MarkRunning()
        {
            lock (_gate)
            {
                if (_state != AgentJobState.Queued) return;
                _state = AgentJobState.Running;
                StartedAt = DateTimeOffset.UtcNow;
            }
        }

        public void MarkCompleted(AgentExecutionResult result)
        {
            lock (_gate)
            {
                _result = result;
                _state = result.ExitCode == 0 && !result.TimedOut ? AgentJobState.Completed : AgentJobState.Failed;
                CompletedAt = DateTimeOffset.UtcNow;
            }
        }

        public void MarkCancelled()
        {
            lock (_gate)
            {
                _state = AgentJobState.Cancelled;
                CompletedAt = DateTimeOffset.UtcNow;
            }
        }

        public void MarkFailed(Exception ex)
        {
            lock (_gate)
            {
                _failure = ex.Message;
                _state = AgentJobState.Failed;
                CompletedAt = DateTimeOffset.UtcNow;
            }
        }

        public AgentJobSnapshot Snapshot()
        {
            lock (_gate)
            {
                return new AgentJobSnapshot(
                    Id,
                    Repository.Name,
                    Kind.ToString().ToLowerInvariant(),
                    Mode == AgentMode.ReadOnly ? "read_only" : "workspace_write",
                    _state.ToString().ToLowerInvariant(),
                    CreatedAt,
                    StartedAt,
                    CompletedAt,
                    _result?.ExitCode,
                    _result?.TimedOut ?? false,
                    _result?.StdOut ?? string.Empty,
                    string.IsNullOrEmpty(_failure) ? _result?.StdErr ?? string.Empty : _failure);
            }
        }
    }
}
