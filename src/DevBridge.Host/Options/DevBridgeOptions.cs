namespace DevBridge.Host.Options;

public sealed class DevBridgeOptions
{
    public string ApiKey { get; set; } = string.Empty;
    public int MaxFileBytes { get; set; } = 1_048_576;
    public int MaxOutputChars { get; set; } = 200_000;
    public int JobTimeoutMinutes { get; set; } = 30;
    public List<RepositoryOptions> Repositories { get; set; } = [];
}

public sealed class RepositoryOptions
{
    public string Name { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
    public bool AllowWrites { get; set; }
    public string GitHubRepository { get; set; } = string.Empty;
    public string DrivePromptRoot { get; set; } = string.Empty;
    public string DriveReportRoot { get; set; } = string.Empty;
    public List<string> DeniedPrefixes { get; set; } =
    [
        ".git/",
        ".env",
        ".ssh/",
        "secrets/"
    ];
}
