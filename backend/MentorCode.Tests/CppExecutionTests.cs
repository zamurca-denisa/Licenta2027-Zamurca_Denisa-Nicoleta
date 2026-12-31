using MentorCode.Api.Services.CodeExecution;
using MentorCode.Api.Services.CodeEvaluation;
using Microsoft.EntityFrameworkCore;

namespace MentorCode.Tests;

public class CppExecutionTests
{
    [DockerTheory]
    [InlineData("#include <iostream>\n#warning compile_notice\nint main(){ int n; std::cin >> n; std::cout << n*2; std::cerr << \"notice\"; }",
        ExecutionStatus.Succeeded, "42", "notice", "compile_notice")]
    [InlineData("int main(){ invalid_symbol; }", ExecutionStatus.CompilationError, "", "", "invalid_symbol")]
    [InlineData("int main(){return 7;}", ExecutionStatus.RuntimeError, "", "", "")]
    [InlineData("#include <cstdio>\nint main(){volatile char *p=new char[256*1024*1024];for(int i=0;i<256*1024*1024;i+=4096)p[i]=1;puts(\"unexpected\");}",
        ExecutionStatus.RuntimeError, "", "", "")]
    [InlineData("int main(){for(;;){} }", ExecutionStatus.TimedOut, "", "", "")]
    [InlineData("#include <cstdio>\nint main(){for(;;) std::puts(\"output\");}", ExecutionStatus.OutputLimitExceeded, null, "", "")]
    public async Task IsolatesCompilationAndRuntimeStreams(string code, ExecutionStatus status,
        string? output, string stderr, string diagnostic)
    {
        var result = await new DockerCodeExecutor().ExecuteAsync(new(CodeLanguage.Cpp, code, "21\n"));
        Assert.Equal(status, result.Status);
        if (output != null) Assert.Equal(output, result.StandardOutput);
        else Assert.Equal(DockerCodeExecutor.OutputLimit, result.StandardOutput.Length);
        Assert.Equal(stderr, result.StandardError);
        Assert.Contains(diagnostic, result.CompilerDiagnostics);
        if (status == ExecutionStatus.RuntimeError) Assert.NotEqual(0, result.ExitCode);
    }

    [DockerTheory]
    [InlineData("int n;std::cin>>n;std::cout<<2*n;", 2)]
    [InlineData("std::cout<<4;", 1)]
    public async Task EvaluatesAllCppCases(string body, int passed)
    {
        using var db = TestDatabase.Create();
        await CodeEvaluationTests.SeedAsync(db, "C++");
        (await db.Submissions.SingleAsync()).Code = "#include <iostream>\nint main(){" + body + "}";
        await db.SaveChangesAsync();
        var result = await CodeEvaluationTests.Evaluator(db, new DockerCodeExecutor()).EvaluateAsync(1);
        Assert.Equal((passed, 2-passed, 0), (result.Passed, result.Failed, result.Unexecuted));
        Assert.Equal(passed == 2 ? EvaluationStatus.Accepted : EvaluationStatus.Failed, result.Status);
    }
}
