using System.Diagnostics;
using System.Text;

namespace MentorCode.Api.Services.CodeExecution;

internal record CliResult(int ExitCode, string Output, string Error, bool OutputExceeded, bool TimedOut);

internal class DockerCli(string executable)
{
    internal async Task<CliResult> RunAsync(string[] arguments, byte[] input, int outputLimit,
        TimeSpan timeout, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true,
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        using var process = Process.Start(start) ?? throw new IOException("Docker CLI did not start.");
        using var deadline = new CancellationTokenSource(timeout);
        using var overflow = new CancellationTokenSource();
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellation, deadline.Token, overflow.Token);
        using var kill = stop.Token.Register(() =>
        {
            try { process.Kill(); } catch (InvalidOperationException) { /* Already exited. */ }
        });
        var gate = new object();
        int remaining = outputLimit;
        async Task<string> CaptureAsync(Stream pipe)
        {
            using var captured = new MemoryStream();
            var buffer = new byte[4096];
            int count;
            while ((count = await pipe.ReadAsync(buffer)) > 0)
            {
                lock (gate)
                {
                    int keep = Math.Min(remaining, count);
                    captured.Write(buffer, 0, keep);
                    remaining -= keep;
                    if (keep < count) overflow.Cancel();
                }
            }
            return Encoding.UTF8.GetString(captured.ToArray());
        }
        async Task FeedAsync()
        {
            try { await process.StandardInput.BaseStream.WriteAsync(input); }
            catch (IOException) { /* The program can exit without consuming stdin. */ }
            finally { process.StandardInput.Close(); }
        }
        var stdout = CaptureAsync(process.StandardOutput.BaseStream);
        var stderr = CaptureAsync(process.StandardError.BaseStream);
        await Task.WhenAll(stdout, stderr, FeedAsync(), process.WaitForExitAsync());
        cancellation.ThrowIfCancellationRequested();
        return new(process.ExitCode, await stdout, await stderr, overflow.IsCancellationRequested, deadline.IsCancellationRequested);
    }
}
