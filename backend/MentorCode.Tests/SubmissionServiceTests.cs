using MentorCode.Api.DTOs;
using MentorCode.Api.Models;
using MentorCode.Api.Repositories;
using MentorCode.Api.Services;

namespace MentorCode.Tests;

public class SubmissionServiceTests
{
    [Theory]
    [InlineData(0, 1, "code", "C#")]
    [InlineData(1, -1, "code", "C#")]
    [InlineData(1, 1, " \t\r\n ", "C#")]
    [InlineData(1, 1, "code", " ")]
    public async Task InvalidSubmissionIsRejected(int studentId, int problemId, string code, string language)
    {
        using var db = TestDatabase.Create();
        var service = new SubmissionService(new SubmissionRepository(db));
        var request = new CreateSubmissionRequest
        {
            StudentId = studentId, ProblemId = problemId, Code = code, Language = language
        };

        Assert.Equal(ServiceStatus.Invalid, (await service.CreateAsync(request)).Status);
        Assert.Empty(db.Submissions);
    }

    [Theory]
    [InlineData(2, 1, "Student not found.")]
    [InlineData(1, 2, "Problem not found.")]
    public async Task MissingParentIsReportedForCreationAndHistory(int studentId, int problemId, string error)
    {
        using var db = TestDatabase.Create();
        db.Students.Add(new Student { Id = 1 });
        db.Problems.Add(new Problem { Id = 1 });
        await db.SaveChangesAsync();
        var service = new SubmissionService(new SubmissionRepository(db));
        var request = new CreateSubmissionRequest
        {
            StudentId = studentId, ProblemId = problemId, Code = "print(1)", Language = "Python"
        };

        var create = await service.CreateAsync(request);
        var history = await service.GetHistoryAsync(studentId, problemId);

        Assert.Equal((ServiceStatus.NotFound, error), (create.Status, create.Error));
        Assert.Equal((ServiceStatus.NotFound, error), (history.Status, history.Error));
        Assert.Empty(db.Submissions);
        Assert.Empty((await service.GetHistoryAsync(1, 1)).Value!);
    }

    [Fact]
    public async Task RepeatedAttemptsPreserveCodeAndStartPending()
    {
        using var db = TestDatabase.Create();
        db.Students.Add(new Student { Id = 1 });
        db.Problems.Add(new Problem { Id = 1 });
        await db.SaveChangesAsync();
        var service = new SubmissionService(new SubmissionRepository(db));
        const string firstCode = "  def total():\r\n\treturn 1  \r\n";
        var request = new CreateSubmissionRequest
        {
            StudentId = 1, ProblemId = 1, Code = firstCode, Language = " Python "
        };

        var first = (await service.CreateAsync(request)).Value!;
        request.Code = "print(2)";
        var second = (await service.CreateAsync(request)).Value!;
        db.ChangeTracker.Clear();
        var history = (await service.GetHistoryAsync(1, 1)).Value!;

        Assert.NotEqual(first.Id, second.Id);
        Assert.Equal(new[] { firstCode, "print(2)" }, history.Select(s => s.Code));
        Assert.All(history, s =>
        {
            Assert.Equal(("Pending", "Python", DateTimeKind.Utc), (s.Status, s.Language, s.SubmittedAt.Kind));
            Assert.Equal((1, 1), (s.StudentId, s.ProblemId));
        });
        Assert.Equal(firstCode, (await service.GetByIdAsync(first.Id)).Value!.Code);
    }

    [Fact]
    public async Task HistoryFiltersByParentAndOrdersByTimeThenId()
    {
        using var db = TestDatabase.Create();
        db.Students.AddRange(new Student { Id = 1 }, new Student { Id = 2 });
        db.Problems.AddRange(new Problem { Id = 1 }, new Problem { Id = 2 });
        var time = DateTime.UtcNow;
        db.Submissions.AddRange(
            new Submission { Id = 5, StudentId = 1, ProblemId = 1, SubmittedAt = time },
            new Submission { Id = 2, StudentId = 1, ProblemId = 1, SubmittedAt = time },
            new Submission { Id = 3, StudentId = 1, ProblemId = 1, SubmittedAt = time.AddDays(-1) },
            new Submission { Id = 4, StudentId = 2, ProblemId = 1, SubmittedAt = time },
            new Submission { Id = 1, StudentId = 1, ProblemId = 2, SubmittedAt = time });
        await db.SaveChangesAsync();
        var service = new SubmissionService(new SubmissionRepository(db));

        var student = (await service.GetHistoryAsync(1, null)).Value!;
        var problem = (await service.GetHistoryAsync(null, 1)).Value!;
        var both = (await service.GetHistoryAsync(1, 1)).Value!;
        Assert.Equal(new[] { 3, 1, 2, 5 }, student.Select(s => s.Id));
        Assert.Equal(new[] { 3, 2, 4, 5 }, problem.Select(s => s.Id));
        Assert.Equal(new[] { 3, 2, 5 }, both.Select(s => s.Id));
    }
}
