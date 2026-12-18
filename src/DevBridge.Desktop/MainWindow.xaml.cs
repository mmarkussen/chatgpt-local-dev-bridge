using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace DevBridge.Desktop;

public partial class MainWindow : Window
{
    private readonly HttpClient _client = new() { Timeout = TimeSpan.FromSeconds(35) };
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(3) };
    private readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web);
    private IReadOnlyList<JobView> _cachedJobs = [];
    private bool _refreshing;

    public MainWindow()
    {
        InitializeComponent();
        AgentCombo.ItemsSource = new[] { "codex", "claude" };
        AgentCombo.SelectedIndex = 0;
        ModeCombo.ItemsSource = new[] { "read_only", "workspace_write" };
        ModeCombo.SelectedIndex = 0;
        EffortCombo.ItemsSource = new[] { "", "low", "medium", "high", "xhigh" };
        EffortCombo.SelectedIndex = 0;
        _timer.Tick += async (_, _) => await Guard(RefreshJobsAsync);
        _timer.Start();
    }

    private ProjectView? Project => ProjectsList.SelectedItem as ProjectView;
    private JobView? Job => JobsList.SelectedItem as JobView;

    private async Task<T> ApiAsync<T>(HttpMethod method, string path, object? body = null)
    {
        if (_client.BaseAddress is null) throw new InvalidOperationException("Connect to your local bridge first.");
        using var request = new HttpRequestMessage(method, path);
        if (body is not null) request.Content = JsonContent.Create(body, options: _json);
        using var response = await _client.SendAsync(request);
        if (!response.IsSuccessStatusCode)
        {
            var details = await response.Content.ReadAsStringAsync();
            throw new InvalidOperationException("Bridge " + (int)response.StatusCode + ": " + details[..Math.Min(details.Length, 300)]);
        }
        return await response.Content.ReadFromJsonAsync<T>(_json)
               ?? throw new InvalidOperationException("Bridge returned an empty response.");
    }

    private async Task Guard(Func<Task> action)
    {
        try { await action(); }
        catch (Exception ex) { StatusText.Text = ex.Message; }
    }

    private async void Connect_Click(object sender, RoutedEventArgs e) => await Guard(async () =>
    {
        if (!Uri.TryCreate(BaseUrlBox.Text, UriKind.Absolute, out var uri) ||
            uri.Scheme != Uri.UriSchemeHttp || !uri.IsLoopback)
            throw new InvalidOperationException("Only a local http://127.0.0.1 bridge is supported.");
        if (string.IsNullOrWhiteSpace(ApiKeyBox.Password))
            throw new InvalidOperationException("The desktop requires a configured local bridge API key.");
        _client.BaseAddress = uri;
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", ApiKeyBox.Password);
        var projects = await ApiAsync<List<ProjectView>>(HttpMethod.Get, "api/projects");
        ProjectsList.ItemsSource = projects;
        ProjectsList.SelectedIndex = -1; // Default to the cross-project overview.
        StatusText.Text = "Connected to the local bridge. Prompts require explicit Start.";
        await RefreshJobsAsync();
    });

    private async void Refresh_Click(object sender, RoutedEventArgs e) => await Guard(RefreshJobsAsync);
    private async void Projects_SelectionChanged(object sender, SelectionChangedEventArgs e) => await Guard(RefreshJobsAsync);
    private async void AllJobs_Click(object sender, RoutedEventArgs e)
    {
        ProjectsList.SelectedIndex = -1;
        await Guard(RefreshJobsAsync);
    }

    private async Task RefreshJobsAsync()
    {
        if (_client.BaseAddress is null || _refreshing) return;
        _refreshing = true;
        try
        {
            var selected = Job?.Id;
            _cachedJobs = await ApiAsync<List<JobView>>(HttpMethod.Get, "api/jobs");
            var list = _cachedJobs.Where(x => Project is null || x.Repository.Equals(Project.Name, StringComparison.OrdinalIgnoreCase)).ToArray();
            JobsList.ItemsSource = list;
            JobsList.SelectedItem = list.FirstOrDefault(x => x.Id == selected);
            if (Job is not null) ShowJob(Job);
            var active = _cachedJobs.Count(x => x.State is "running" or "queued");
            StatusText.Text = "Jobs: " + _cachedJobs.Count + ", active: " + active +
                " across " + _cachedJobs.Select(x => x.Repository).Distinct(StringComparer.OrdinalIgnoreCase).Count() +
                " projects. Selected filter: " + (Project?.Name ?? "all");
        }
        finally { _refreshing = false; }
    }

    private void Jobs_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (Job is not null) ShowJob(Job);
    }

    private void ShowJob(JobView job)
    {
        JobInfo.Text = job.Label + " | " + job.CreatedAt.ToLocalTime().ToString("g") +
                       " | exit=" + job.ExitCode + " | timed out=" + job.TimedOut;
        OutputBox.Text = "STDOUT\n" + job.StdOut + "\n\nSTDERR\n" + job.StdErr;
        if (!string.IsNullOrWhiteSpace(job.Model)) ModelBox.Text = job.Model;
        if (!string.IsNullOrWhiteSpace(job.Effort)) EffortCombo.SelectedItem = job.Effort;
    }

    private async void Issue_Click(object sender, RoutedEventArgs e) => await Guard(async () =>
    {
        if (Project is null || !int.TryParse(IssueBox.Text, out var n) || n <= 0)
            throw new InvalidOperationException("Choose a project and a positive Issue number.");
        var preview = await ApiAsync<PromptPreview>(HttpMethod.Post, "api/prompts/github", new { Repository = Project.Name, Issue = n });
        PromptBox.Text = preview.Content;
        SourceText.Text = preview.Source + " | SHA-256 " + preview.Sha256 + " | UNTRUSTED; inspect before Start";
    });

    private async void Drive_Click(object sender, RoutedEventArgs e) => await Guard(async () =>
    {
        if (Project is null) throw new InvalidOperationException("Choose a project.");
        var preview = await ApiAsync<PromptPreview>(HttpMethod.Post, "api/prompts/drive",
            new { Repository = Project.Name, Filename = DriveFileBox.Text });
        PromptBox.Text = preview.Content;
        SourceText.Text = preview.Source + " | SHA-256 " + preview.Sha256 + " | UNTRUSTED; inspect before Start";
    });

    private async void Start_Click(object sender, RoutedEventArgs e) => await Guard(async () =>
    {
        if (Project is null) throw new InvalidOperationException("Choose a project.");
        if (string.IsNullOrWhiteSpace(PromptBox.Text)) throw new InvalidOperationException("Enter a prompt.");
        var mode = ModeCombo.SelectedItem?.ToString() ?? "read_only";
        if (mode == "workspace_write")
        {
            if (!Project.AllowWrites || MessageBox.Show("The selected agent may modify the repository. Continue?",
                "Explicit write authorization", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
                return;
        }
        var job = await ApiAsync<JobView>(HttpMethod.Post, "api/jobs", new {
            Repository = Project.Name, Agent = AgentCombo.SelectedItem?.ToString() ?? "codex",
            Mode = mode, Prompt = PromptBox.Text, Model = Optional(ModelBox.Text),
            Effort = Optional(EffortCombo.SelectedItem?.ToString())
        });
        StatusText.Text = "Started/queued " + job.Id + " for " + job.Repository;
        await RefreshJobsAsync();
    });

    private async void Review_Click(object sender, RoutedEventArgs e) => await Guard(async () =>
    {
        if (Job is null) throw new InvalidOperationException("Select a completed Codex job.");
        var job = await ApiAsync<JobView>(HttpMethod.Post, "api/jobs/" + Job.Id + "/review",
            new { Model = "claude-opus-5-5", Effort = "high" });
        StatusText.Text = "Independent Claude read-only reviewer queued: " + job.Id;
        await RefreshJobsAsync();
    });

    private async void Steer_Click(object sender, RoutedEventArgs e) => await Guard(async () =>
    {
        if (Job is null || string.IsNullOrWhiteSpace(SteerBox.Text))
            throw new InvalidOperationException("Select an existing job and enter a new steer prompt.");
        var next = await ApiAsync<JobView>(HttpMethod.Post, "api/jobs/" + Job.Id + "/steer",
            new { Prompt = SteerBox.Text, Model = Optional(ModelBox.Text), Effort = Optional(EffortCombo.SelectedItem?.ToString()) });
        StatusText.Text = "Queued new CLI job " + next.Id + ". This does not resume or inject into an active session.";
        SteerBox.Clear();
        await RefreshJobsAsync();
    });

    private async void Cancel_Click(object sender, RoutedEventArgs e) => await Guard(async () =>
    {
        if (Job is null) return;
        await ApiAsync<JobView>(HttpMethod.Post, "api/jobs/" + Job.Id + "/cancel", new { });
        StatusText.Text = "Cancellation requested for " + Job.Id;
        await RefreshJobsAsync();
    });

    private async void Report_Click(object sender, RoutedEventArgs e) => await Guard(async () =>
    {
        if (Job is null) throw new InvalidOperationException("Select a terminal job.");
        var report = await ApiAsync<ReportResult>(HttpMethod.Post, "api/jobs/" + Job.Id + "/report", new { });
        StatusText.Text = "Markdown report exported: " + report.Path + " (SHA-256 " + report.Sha256 + ")";
    });

    private async void Publish_Click(object sender, RoutedEventArgs e) => await Guard(async () =>
    {
        if (Job is null || Project is null || !int.TryParse(IssueBox.Text, out var issue) || issue <= 0)
            throw new InvalidOperationException("Select a terminal job and a GitHub Issue number.");
        if (MessageBox.Show("Publish bounded job transcript to " + Project.GitHubRepository +
                " issue #" + issue + "? Review outputs for sensitive information first.",
                "External publication", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
            return;
        var report = await ApiAsync<ReportResult>(HttpMethod.Post, "api/jobs/" + Job.Id + "/publish", new { Issue = issue });
        StatusText.Text = "GitHub Issue publication reported: " + report.Published + ". Check the Issue before retrying.";
    });

    private static string? Optional(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private sealed record ProjectView(string Name, string RootPath, bool AllowWrites, string GitHubRepository,
        bool HasDrivePrompts, bool HasDriveReports);
    private sealed record PromptPreview(string Source, string Sha256, string Content);
    private sealed record ReportResult(string Path, string Sha256, bool Published);
    private sealed record JobView(string Id, string Repository, string Agent, string Mode, string State,
        DateTimeOffset CreatedAt, DateTimeOffset? StartedAt, DateTimeOffset? CompletedAt,
        int? ExitCode, bool TimedOut, string StdOut, string StdErr, string? Model, string? Effort)
    {
        public string Label => State.PadRight(10) + " " + Repository.PadRight(15) + " " +
            Agent.PadRight(6) + " " + Id[..Math.Min(8, Id.Length)];
    }
}
