using MentorCode.Api.DTOs;
using MentorCode.Api.Repositories;
using MentorCode.Api.Services;

namespace MentorCode.Tests;

public class ProblemServiceTests
{
    [Theory]
    [InlineData(" ", "Description", "Easy", "Arrays")]
    [InlineData("Title", "", "Easy", "Arrays")]
    [InlineData("Title", "Description", "", "Arrays")]
    [InlineData("Title", "Description", "Advanced", "Arrays")]
    [InlineData("Title", "Description", "Easy", " ")]
    public async Task InvalidProblemIsRejected(string title, string description, string difficulty, string concept)
    {
        using var db = TestDatabase.Create();
        var service = new ProblemService(new ProblemRepository(db));
        var request = new ProblemRequest
        {
            Title = title, Description = description, Difficulty = difficulty, Concept = concept
        };

        var result = await service.CreateAsync(request);

        Assert.Equal(ServiceStatus.Invalid, result.Status);
        Assert.Empty(db.Problems);
    }

    [Fact]
    public async Task ProblemsCanBeFilteredUpdatedAndDeleted()
    {
        using var db = TestDatabase.Create();
        var service = new ProblemService(new ProblemRepository(db));
        var request = new ProblemRequest
        {
            Title = " Sum ", Description = " Add values. ", Difficulty = " eAsY ", Concept = " Arrays "
        };

        var first = (await service.CreateAsync(request)).Value!;
        Assert.Equal(("Sum", "Add values.", "Easy", "Arrays"),
            (first.Title, first.Description, first.Difficulty, first.Concept));
        var createdAt = first.CreatedAt;

        request.Difficulty = "hard";
        var second = (await service.CreateAsync(request)).Value!;
        request.Concept = "Loops";
        await service.CreateAsync(request);

        var filtered = await service.GetAllAsync(" HARD ", " Arrays ");
        Assert.Equal(second.Id, Assert.Single(filtered.Value!).Id);
        Assert.Equal(ServiceStatus.Invalid, (await service.GetAllAsync("unknown", null)).Status);

        request.Difficulty = " medium ";
        var updated = (await service.UpdateAsync(first.Id, request)).Value!;
        Assert.Equal(("Medium", "Loops", createdAt), (updated.Difficulty, updated.Concept, updated.CreatedAt));

        Assert.Equal(ServiceStatus.Success, (await service.DeleteAsync(first.Id)).Status);
        Assert.Equal(ServiceStatus.NotFound, (await service.GetByIdAsync(first.Id)).Status);
    }
}
