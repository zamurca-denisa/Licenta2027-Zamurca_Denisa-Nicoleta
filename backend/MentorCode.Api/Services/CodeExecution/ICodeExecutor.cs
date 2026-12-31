namespace MentorCode.Api.Services.CodeExecution;

public enum CodeLanguage { Python, Cpp }

public record ExecutionRequest(CodeLanguage Language, string Source, string StandardInput = "");

public enum ExecutionStatus { Succeeded, RuntimeError, TimedOut, OutputLimitExceeded, Unavailable, CompilationError }

public record ExecutionResult(ExecutionStatus Status, string StandardOutput, string StandardError,
    int? ExitCode, TimeSpan Duration, string CompilerDiagnostics = "");

public interface ICodeExecutor
{
    Task<ExecutionResult> ExecuteAsync(ExecutionRequest request, CancellationToken cancellationToken = default);
}
