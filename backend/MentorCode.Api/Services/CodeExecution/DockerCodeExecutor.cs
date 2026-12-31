using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace MentorCode.Api.Services.CodeExecution;

public sealed class DockerCodeExecutor : ICodeExecutor
{
    internal const string Image = "python:3.13.12-slim-bookworm@sha256:a58daefb915e1e03ad48f3ca4df8832065412c5c35cacb9d39f4229184de12b6";
    internal const int OutputLimit = 64 * 1024;
    internal const int MaxInputBytes = 64 * 1024;
    internal string InstanceId { get; } = Guid.NewGuid().ToString("N");
    private static readonly SemaphoreSlim Slots = new(2, 2);
    private readonly DockerCli docker;
    public DockerCodeExecutor() : this("docker") { }
    internal DockerCodeExecutor(string executable) => docker = new(executable);

    // Read exactly the source frame, leaving the rest of fd 0 for Python input().
    private const string Bootstrap = """
        import os, sys
        stream = open(0, "rb", buffering=0, closefd=False)
        remaining = int(stream.readline())
        with open("/tmp/main.py", "wb") as script:
            while remaining:
                chunk = stream.read(min(remaining, 65536))
                if not chunk:
                    raise EOFError("incomplete source")
                script.write(chunk)
                remaining -= len(chunk)
        os.execv(sys.executable, [sys.executable, "-I", "-B", "-u", "/tmp/main.py"])
        """;

    public async Task<ExecutionResult> ExecuteAsync(ExecutionRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!Enum.IsDefined(request.Language)) throw new NotSupportedException("Unsupported language.");
        if (Encoding.UTF8.GetByteCount(request.Source) > MaxInputBytes || Encoding.UTF8.GetByteCount(request.StandardInput) > MaxInputBytes)
            throw new ArgumentException("Source and stdin may each contain at most 65536 UTF-8 bytes.");
        await Slots.WaitAsync(cancellationToken);
        try { return await ExecuteInContainerAsync(request, cancellationToken); }
        finally { Slots.Release(); }
    }

    private Task<CliResult> ControlAsync(params string[] args) =>
        docker.RunAsync(args, [], 4096, TimeSpan.FromSeconds(15), CancellationToken.None);

    private async Task<ExecutionResult> ExecuteInContainerAsync(ExecutionRequest request, CancellationToken cancellation)
    {
        bool cpp = request.Language == CodeLanguage.Cpp;
        string name = "mentorcode-execution-" + Guid.NewGuid().ToString("N");
        string memory = cpp ? "512m" : "128m";
        string[] command = cpp
            ? ["--tmpfs", "/build:rw,exec,nosuid,nodev,size=16m,mode=1777", CppContainer.Image, "sleep", "infinity"]
            : [Image, "python", "-I", "-B", "-u", "-c", Bootstrap];
        var watch = Stopwatch.StartNew();
        ExecutionResult Unavailable() => new(ExecutionStatus.Unavailable, "", "Docker executor unavailable.", null, watch.Elapsed);
        ExecutionResult result = Unavailable();
        bool mayExist = false;
        try
        {
            cancellation.ThrowIfCancellationRequested();
            mayExist = true;
            var create = await ControlAsync(["create", "--pull=never", "--name", name, "--label", $"mentorcode.executor={InstanceId}",
                "--interactive", "--network=none", "--read-only", "--user=65534:65534", "--cap-drop=ALL",
                "--security-opt=no-new-privileges", "--cpus=0.5", $"--memory={memory}", $"--memory-swap={memory}",
                "--pids-limit=32", "--ulimit", "nofile=64:64", "--ulimit", "core=0:0", "--log-driver=none",
                // Docker CLI can otherwise inject proxy URLs from the local client's configuration.
                "--env=HTTP_PROXY=", "--env=http_proxy=", "--env=HTTPS_PROXY=", "--env=https_proxy=",
                "--env=FTP_PROXY=", "--env=ftp_proxy=", "--env=ALL_PROXY=", "--env=all_proxy=",
                "--env=NO_PROXY=", "--env=no_proxy=",
                "--ipc=none", "--tmpfs", "/tmp:rw,noexec,nosuid,nodev,size=8m,mode=1777", "--workdir=/tmp",
                .. command]);
            cancellation.ThrowIfCancellationRequested();
            if (cpp && create.ExitCode == 0 && !create.TimedOut)
                result = await CppContainer.ExecuteAsync(docker, name, request, watch, cancellation);
            else if (create.ExitCode == 0 && !create.TimedOut)
            {
                var prefix = Encoding.UTF8.GetByteCount(request.Source).ToString(CultureInfo.InvariantCulture) + "\n";
                var input = Encoding.UTF8.GetBytes(prefix + request.Source + request.StandardInput);
                var run = await docker.RunAsync(["start", "--attach", "--interactive", name], input,
                    OutputLimit, TimeSpan.FromSeconds(5), cancellation);
                var elapsed = watch.Elapsed;
                if (run.OutputExceeded || run.TimedOut)
                    result = new(run.OutputExceeded ? ExecutionStatus.OutputLimitExceeded : ExecutionStatus.TimedOut,
                        run.Output, run.Error, null, elapsed);
                else
                {
                    // CLI errors and valid Python exit codes (including 125-127) can overlap.
                    var state = await ControlAsync("inspect", "--format", "{{.State.Status}}:{{.State.ExitCode}}", name);
                    if (state.ExitCode == 0 && state.Output.Trim() == $"exited:{run.ExitCode}")
                        result = new(run.ExitCode == 0 ? ExecutionStatus.Succeeded : ExecutionStatus.RuntimeError,
                            run.Output, run.Error, run.ExitCode, elapsed);
                }
            }
        }
        catch (Win32Exception) { result = Unavailable(); }
        catch (IOException) { result = Unavailable(); }
        finally
        {
            if (mayExist && !await RemoveAsync(name)) result = Unavailable();
        }
        cancellation.ThrowIfCancellationRequested();
        return result;
    }

    private async Task<bool> RemoveAsync(string name)
    {
        for (int attempt = 0; attempt < 2; attempt++)
        {
            try
            {
                var rm = await ControlAsync("rm", "--force", "--volumes", name);
                if (rm.ExitCode == 0 || rm.Error.Contains("No such container", StringComparison.OrdinalIgnoreCase)) return true;
            }
            catch (Win32Exception) { return false; }
            catch (IOException) { /* Retry cleanup with a fresh CLI process. */ }
        }
        return false;
    }
}
