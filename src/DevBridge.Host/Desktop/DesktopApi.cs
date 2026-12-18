using DevBridge.Host.Agents;
using DevBridge.Host.Repositories;

namespace DevBridge.Host.Desktop;

public sealed record DesktopStartRequest(string Repository, string Agent, string Mode, string Prompt,
    string? Model = null, string? Effort = null);
public sealed record DesktopReviewRequest(string? Model = null, string? Effort = null);
public sealed record DesktopSteerRequest(string Prompt, string? Model = null, string? Effort = null);
public sealed record DesktopSourceRequest(string Repository, string? Filename = null, int? Issue = null);
public sealed record DesktopPublishRequest(int Issue);

public static class DesktopApi
{
    // All endpoints below pass through ApiKeyMiddleware. No untrusted source starts a job automatically.
    public static IEndpointRouteBuilder MapDesktopApi(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/projects", (RepoRegistry repos) => Results.Ok(repos.List()));
        app.MapGet("/api/jobs", (AgentJobRegistry jobs) => Results.Ok(jobs.List()));
        app.MapGet("/api/jobs/{id}", (string id, AgentJobRegistry jobs) =>
            Try(() => jobs.Detail(id)));
        app.MapPost("/api/jobs", (DesktopStartRequest request, RepoRegistry repos, AgentJobRegistry jobs) =>
            Try(() => jobs.Start(repos.Get(request.Repository), ParseAgent(request.Agent),
                ParseMode(request.Mode), request.Prompt, request.Model, request.Effort)));
        app.MapPost("/api/jobs/{id}/cancel", (string id, AgentJobRegistry jobs) =>
            Try(() => jobs.Cancel(id)));
        app.MapPost("/api/jobs/{id}/review", (string id, DesktopReviewRequest request, RepoRegistry repos, AgentJobRegistry jobs) =>
            Try(() =>
            {
                var job = jobs.Get(id);
                return jobs.StartClaudeReview(repos.Get(job.Repository), id, request.Model, request.Effort);
            }));
        app.MapPost("/api/jobs/{id}/steer", (string id, DesktopSteerRequest request, RepoRegistry repos, AgentJobRegistry jobs) =>
            Try(() =>
            {
                var original = jobs.Get(id);
                // CLI exec is noninteractive. This is a queued NEW job, not injection into a running TUI.
                var note = "New independent CLI job following " + id + ". Prior session is not resumed.\n\n" + request.Prompt;
                return jobs.Start(repos.Get(original.Repository), ParseAgent(original.Agent),
                    ParseMode(original.Mode), note, request.Model ?? original.Model, request.Effort ?? original.Effort);
            }));
        app.MapPost("/api/prompts/drive", (DesktopSourceRequest request, DesktopSources sources, RepoRegistry repos) =>
            Try(() => sources.ReadDrive(repos.Get(request.Repository), request.Filename ?? "")));
        app.MapPost("/api/prompts/github", async (DesktopSourceRequest request, DesktopSources sources, RepoRegistry repos,
            CancellationToken cancellationToken) =>
        {
            try { return Results.Ok(await sources.ReadIssueAsync(repos.Get(request.Repository), request.Issue ?? 0, cancellationToken)); }
            catch (Exception ex) { return Error(ex); }
        });
        app.MapPost("/api/jobs/{id}/report", (string id, DesktopReports reports, AgentJobRegistry jobs, RepoRegistry repos) =>
            Try(() =>
            {
                var detail = jobs.Detail(id);
                return reports.Export(repos.Get(detail.Job.Repository), detail);
            }));
        app.MapPost("/api/jobs/{id}/publish", async (string id, DesktopPublishRequest request,
            DesktopReports reports, AgentJobRegistry jobs, RepoRegistry repos, CancellationToken cancellationToken) =>
        {
            try
            {
                var detail = jobs.Detail(id);
                return Results.Ok(await reports.PublishAsync(repos.Get(detail.Job.Repository), detail, request.Issue, cancellationToken));
            }
            catch (Exception ex) { return Error(ex); }
        });
        return app;
    }

    private static AgentKind ParseAgent(string value) => value?.Trim().ToLowerInvariant() switch
    {
        "codex" => AgentKind.Codex,
        "claude" => AgentKind.Claude,
        _ => throw new ArgumentException("Agent must be codex or claude.")
    };
    private static AgentMode ParseMode(string value) => value?.Trim().ToLowerInvariant() switch
    {
        "read_only" => AgentMode.ReadOnly,
        "workspace_write" => AgentMode.WorkspaceWrite,
        _ => throw new ArgumentException("Mode must be read_only or workspace_write.")
    };
    private static IResult Try<T>(Func<T> action)
    {
        try { return Results.Ok(action()); }
        catch (Exception ex) { return Error(ex); }
    }
    private static IResult Error(Exception exception) => exception switch
    {
        KeyNotFoundException => Results.NotFound(new { Error = "Unknown repository or job." }),
        UnauthorizedAccessException => Results.Problem("This operation is not authorized by repository configuration.",
            statusCode: StatusCodes.Status403Forbidden),
        ArgumentException => Results.BadRequest(new { Error = exception.Message }),
        InvalidOperationException => Results.BadRequest(new { Error = exception.Message }),
        FileNotFoundException => Results.NotFound(new { Error = "Requested file was not found." }),
        _ => Results.Problem("Operation failed. Consult local diagnostic logs.", statusCode: StatusCodes.Status500InternalServerError)
    };
}
