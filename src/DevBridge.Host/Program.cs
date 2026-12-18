using DevBridge.Host.Agents;
using DevBridge.Host.Options;
using DevBridge.Host.Repositories;
using DevBridge.Host.Security;
using DevBridge.Host.Tools;
using DevBridge.Host.Desktop;
using ModelContextProtocol.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Configuration.AddJsonFile("appsettings.local.json", optional: true, reloadOnChange: true);
builder.Services.Configure<DevBridgeOptions>(builder.Configuration.GetSection("DevBridge"));

builder.Services.AddSingleton<RepoRegistry>();
builder.Services.AddSingleton<PathGuard>();
builder.Services.AddSingleton<ProcessRunner>();
builder.Services.AddSingleton<RepoFileService>();
builder.Services.AddSingleton<GitService>();
builder.Services.AddSingleton<IAgentAdapter, CodexCliAdapter>();
builder.Services.AddSingleton<IAgentAdapter, ClaudeCodeCliAdapter>();
builder.Services.AddSingleton<AgentJobRegistry>();
builder.Services.AddSingleton<DesktopSources>();
builder.Services.AddSingleton<DesktopReports>();

builder.Services
    .AddMcpServer()
    .WithHttpTransport(options => options.Stateless = true)
    .WithTools<RepoTools>()
    .WithTools<AgentTools>();

var app = builder.Build();

app.UseMiddleware<ApiKeyMiddleware>();

app.MapGet("/health", () => Results.Ok(new
{
    service = "chatgpt-local-dev-bridge",
    status = "ok",
    utc = DateTimeOffset.UtcNow
}));

app.MapMcp("/mcp");
app.MapDesktopApi();

app.Run();
