using System.Diagnostics;
using System.Text;

namespace DevBridge.Host.Agents;

public sealed class ProcessRunner
{
    public async Task<AgentExecutionResult> RunAsync(
        string executable,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        TimeSpan timeout,
        int maxOutputChars,
        CancellationToken cancellationToken,
        Action<string, bool>? onOutput = null)
    {
        using var timeoutCts = new CancellationTokenSource(timeout);
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token);

        var startInfo = new ProcessStartInfo
        {
            FileName = executable,
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        foreach (var argument in arguments)
            startInfo.ArgumentList.Add(argument);

        using var process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
        try
        {
            if (!process.Start())
                throw new InvalidOperationException($"Failed to start executable '{executable}'.");
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return new AgentExecutionResult(-1, string.Empty, ex.Message, false);
        }

        var stdoutTask = ReadBoundedAsync(process.StandardOutput, maxOutputChars, linkedCts.Token, text => onOutput?.Invoke(text, false));
        var stderrTask = ReadBoundedAsync(process.StandardError, maxOutputChars, linkedCts.Token, text => onOutput?.Invoke(text, true));
        var timedOut = false;

        try
        {
            await process.WaitForExitAsync(linkedCts.Token);
        }
        catch (OperationCanceledException) when (timeoutCts.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            timedOut = true;
            TryKill(process);
        }
        catch (OperationCanceledException)
        {
            TryKill(process);
            throw;
        }

        if (!process.HasExited)
            await process.WaitForExitAsync(CancellationToken.None);

        var stdout = await IgnoreCancellation(stdoutTask);
        var stderr = await IgnoreCancellation(stderrTask);
        return new AgentExecutionResult(process.ExitCode, stdout, stderr, timedOut);
    }

    private static async Task<string> ReadBoundedAsync(StreamReader reader, int maxChars, CancellationToken cancellationToken,
        Action<string>? onChunk)
    {
        var builder = new StringBuilder(Math.Min(maxChars, 16_384));
        var buffer = new char[4096];
        var truncated = false;
        while (true)
        {
            var read = await reader.ReadAsync(buffer.AsMemory(), cancellationToken);
            if (read == 0)
                break;
            var remaining = maxChars - builder.Length;
            if (remaining > 0)
            {
                var accepted = new string(buffer, 0, Math.Min(read, remaining));
                builder.Append(accepted);
                onChunk?.Invoke(accepted);
            }
            if (read > remaining)
                truncated = true;
        }
        if (truncated)
            builder.AppendLine().Append("[output truncated by DevBridge]");
        return builder.ToString();
    }

    private static async Task<string> IgnoreCancellation(Task<string> task)
    {
        try { return await task; }
        catch (OperationCanceledException) { return string.Empty; }
    }

    private static void TryKill(Process process)
    {
        try
        {
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
        }
        catch
        {
            // Best-effort process-tree termination. The terminal result still records the original cancellation/timeout.
        }
    }
}
