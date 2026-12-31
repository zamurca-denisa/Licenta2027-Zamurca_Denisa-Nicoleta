using MentorCode.Api.DTOs;
using MentorCode.Api.Models;
using MentorCode.Api.Services;

namespace MentorCode.Tests;

public class ProblemTestCaseServiceTests
{
    [Theory]
    [InlineData(null, "")]
    [InlineData("", null)]
    [InlineData("a\0b", "")]
    [InlineData("", "a\0b")]
    public async Task InvalidTextDoesNotCreateRows(string? input, string? expected)
    {
        using var db = TestDatabase.Create();
        db.Problems.Add(new Problem { Id = 1 });
        await db.SaveChangesAsync();
        var service = new ProblemTestCaseService(new(db));
        Assert.Equal(ServiceStatus.Invalid, (await service.SaveAsync(1, null, new(input, expected))).Status);
        Assert.Empty(db.ProblemTestCases);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task EnforcesExactUtf8BoundaryAndPreservesStoredTextAfterRejectedEdit(bool checkInput)
    {
        using var db = TestDatabase.Create();
        db.Problems.Add(new Problem { Id = 1 });
        await db.SaveChangesAsync();
        var service = new ProblemTestCaseService(new(db));
        var limit = new string('é', 32768);
        ProblemTestCaseRequest Request(string value) => checkInput ? new(value, "") : new("", value);
        var item = (await service.SaveAsync(1, null, Request(limit))).Value!;
        Assert.Equal(ServiceStatus.Invalid, (await service.SaveAsync(1, item.Id, Request(limit + "x"))).Status);
        db.ChangeTracker.Clear();
        var stored = Assert.Single((await service.ListAsync(1, true)).Value!);
        Assert.Equal(limit, checkInput ? stored.Input : stored.ExpectedOutput);
        Assert.Empty((await service.ListAsync(1, false)).Value!);
        Assert.Equal(ServiceStatus.NotFound, (await service.ListAsync(2, true)).Status);
        Assert.Equal(ServiceStatus.NotFound, (await service.SaveAsync(2, null, Request(""))).Status);
    }
}
