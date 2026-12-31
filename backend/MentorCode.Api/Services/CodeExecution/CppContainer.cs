using System.Diagnostics;
using System.Text;

namespace MentorCode.Api.Services.CodeExecution;

internal static class CppContainer
{
    internal const string Image = "gcc:14.3.0-bookworm@sha256:5e927c284bf55a7dc796262e311a0703344f62f41f5621eb56843111b1d37e15";

    internal static async Task<ExecutionResult> ExecuteAsync(DockerCli docker, string name, ExecutionRequest request,
        Stopwatch watch, CancellationToken token)
    {
        Task<CliResult> Run(string[] args, byte[] input, int seconds) =>
            docker.RunAsync(args, input, DockerCodeExecutor.OutputLimit, TimeSpan.FromSeconds(seconds), token);
        ExecutionResult Unavailable() => new(ExecutionStatus.Unavailable, "", "Docker executor unavailable.", null, watch.Elapsed);
        var start = await Run(["start", name], [], 15);
        if (start.ExitCode != 0 || start.TimedOut) return Unavailable();

        var build = await Run(["exec", "-i", name, "g++", "-std=c++17", "-O0", "-x", "c++", "-",
            "-o", "/build/program"], Encoding.UTF8.GetBytes(request.Source), 20);
        string diagnostics = build.Output + build.Error;
        if (build.TimedOut || build.OutputExceeded)
            return new(build.OutputExceeded ? ExecutionStatus.OutputLimitExceeded : ExecutionStatus.TimedOut,
                "", "", null, watch.Elapsed, diagnostics);
        if (build.ExitCode != 0)
        {
            var state = await Run(["inspect", "--format", "{{.State.Running}}", name], [], 15);
            if (state.ExitCode != 0 || state.TimedOut) return Unavailable();
            return new(ExecutionStatus.CompilationError, "", "", build.ExitCode, watch.Elapsed, diagnostics);
        }

        // Apply the runtime cgroup budget before starting the binary; the tmpfs stays in this container.
        var update = await Run(["update", "--memory=128m", "--memory-swap=128m", name], [], 15);
        if (update.ExitCode != 0 || update.TimedOut) return Unavailable();
        var run = await Run(["exec", "-i", name, "/build/program"], Encoding.UTF8.GetBytes(request.StandardInput), 5);
        if (run.OutputExceeded || run.TimedOut)
            return new(run.OutputExceeded ? ExecutionStatus.OutputLimitExceeded : ExecutionStatus.TimedOut,
                run.Output, run.Error, null, watch.Elapsed, diagnostics);
        if (run.ExitCode != 0)
        {
            var state = await Run(["inspect", "--format", "{{.State.Status}}", name], [], 15);
            if (state.ExitCode != 0 || state.TimedOut) return Unavailable();
        }
        return new(run.ExitCode == 0 ? ExecutionStatus.Succeeded : ExecutionStatus.RuntimeError,
            run.Output, run.Error, run.ExitCode, watch.Elapsed, diagnostics);
    }
}
