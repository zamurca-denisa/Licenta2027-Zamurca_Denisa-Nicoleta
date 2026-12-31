using System.Diagnostics;
using MentorCode.Api.Services.CodeExecution;

namespace MentorCode.Tests;

public class CodeExecutionTests
{
    [Fact]
    public async Task MissingDockerNeverFallsBackToHostExecution()
    {
        var executor = new DockerCodeExecutor("mentorcode-missing-" + Guid.NewGuid().ToString("N"));
        var result = await executor.ExecuteAsync(new(CodeLanguage.Python, "print(42)"));
        Assert.Equal(ExecutionStatus.Unavailable, result.Status);
        Assert.Null(result.ExitCode);
        Assert.Empty(result.StandardOutput);
    }

    [Fact]
    public async Task RejectsUnsupportedLanguageAndOversizedUtf8PayloadBeforeLaunch()
    {
        var executor = new DockerCodeExecutor();
        await Assert.ThrowsAsync<NotSupportedException>(() => executor.ExecuteAsync(new((CodeLanguage)99, "")));
        await Assert.ThrowsAsync<ArgumentException>(() => executor.ExecuteAsync(new(CodeLanguage.Python, new string('é', 32769))));
        await Assert.ThrowsAsync<ArgumentException>(() => executor.ExecuteAsync(new(CodeLanguage.Python, "", new string('x', 65537))));
    }
}

public class DockerTheoryAttribute : TheoryAttribute
{
    public DockerTheoryAttribute()
    {
        if (Environment.GetEnvironmentVariable("MENTORCODE_TEST_DOCKER") != "1")
            Skip = "Set MENTORCODE_TEST_DOCKER=1 to run Linux container tests.";
    }
}

public class DockerExecutionTests
{
    private readonly DockerCodeExecutor executor = new();

    private async Task<string> ContainersAsync()
    {
        var start = new ProcessStartInfo("docker")
        {
            UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true,
            ArgumentList = { "ps", "-aq", "--filter", $"label=mentorcode.executor={executor.InstanceId}" }
        };
        using var process = Process.Start(start)!;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var output = await process.StandardOutput.ReadToEndAsync(timeout.Token);
        await process.WaitForExitAsync(timeout.Token);
        Assert.Equal(0, process.ExitCode);
        return output.Trim();
    }

    [DockerTheory]
    [InlineData("print(6 * 7)", "", ExecutionStatus.Succeeded, 0, "42\n", "")]
    [InlineData("import sys; print(input()); print(input()); print('notice', file=sys.stderr)", "unu\ndoi ț\n",
        ExecutionStatus.Succeeded, 0, "unu\ndoi ț\n", "notice")]
    [InlineData("if :", "", ExecutionStatus.RuntimeError, 1, "", "SyntaxError")]
    [InlineData("print(1/0)", "", ExecutionStatus.RuntimeError, 1, "", "ZeroDivisionError")]
    [InlineData("raise SystemExit(125)", "", ExecutionStatus.RuntimeError, 125, "", "")]
    [InlineData("while True: pass", "", ExecutionStatus.TimedOut, null, "", "")]
    [InlineData("import sys; sys.stderr.write('a'*40000); print('b'*70000)", "", ExecutionStatus.OutputLimitExceeded, null, null, "")]
    [InlineData("import socket; print(sorted(name for _, name in socket.if_nameindex()))", "",
        ExecutionStatus.Succeeded, 0, "['lo']\n", "")]
    [InlineData("import os; print(os.getuid()); open('/mentorcode-write-test', 'w')", "",
        ExecutionStatus.RuntimeError, 1, "65534\n", "Read-only file system")]
    public async Task ExecutesControlledProgramAndRemovesContainer(string code, string input, ExecutionStatus status,
        int? exit, string? expectedOutput, string error)
    {
        var result = await executor.ExecuteAsync(new(CodeLanguage.Python, code, input));
        Assert.Empty(await ContainersAsync());
        Assert.Equal(status, result.Status);
        Assert.Equal(exit, result.ExitCode);
        if (expectedOutput != null) Assert.Equal(expectedOutput, result.StandardOutput);
        Assert.Contains(error, result.StandardError);
        if (status == ExecutionStatus.OutputLimitExceeded)
            Assert.Equal(DockerCodeExecutor.OutputLimit, result.StandardOutput.Length + result.StandardError.Length);
        Assert.True(result.Duration > TimeSpan.Zero);
    }

    [DockerTheory]
    [InlineData("while True: pass")]
    public async Task CancellationRemovesAllocatedContainer(string program)
    {
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        var run = executor.ExecuteAsync(new(CodeLanguage.Python, program), cancellation.Token);
        try
        {
            while (string.IsNullOrEmpty(await ContainersAsync()))
            {
                Assert.False(run.IsCompleted);
                await Task.Delay(50, cancellation.Token);
            }
        }
        finally { cancellation.Cancel(); }
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run);
        Assert.Empty(await ContainersAsync());
    }
}
