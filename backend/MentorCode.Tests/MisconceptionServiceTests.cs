using MentorCode.Api.DTOs;
using MentorCode.Api.Models;
using MentorCode.Api.Repositories;
using MentorCode.Api.Services;

namespace MentorCode.Tests;

public class MisconceptionServiceTests
{
    [Fact]
    public async Task RegistrationPreservesDisplayNameAndScopesConceptUniquenessToStudent()
    {
        using var db = TestDatabase.Create();
        db.Students.AddRange(new Student { Id = 1 }, new Student { Id = 2 });
        await db.SaveChangesAsync();
        var service = new MisconceptionService(new(db), new(db));
        var request = new CreateMisconceptionRequest { Concept = " Bucle ", Description = " Loop bounds " };

        Assert.Empty((await service.GetForStudentAsync(1)).Value!);
        var first = await service.CreateAsync(1, request);
        Assert.Equal(ServiceStatus.Success, first.Status);
        request.Concept = "bucle";
        Assert.Equal(ServiceStatus.Conflict, (await service.CreateAsync(1, request)).Status);
        Assert.Equal(ServiceStatus.Success, (await service.CreateAsync(2, request)).Status);
        request.Concept = "Arrays";
        var second = await service.CreateAsync(1, request);
        db.ChangeTracker.Clear();

        var stored = await new MisconceptionRepository(db).FindByConceptAsync(1, "BUCLE");
        Assert.NotNull(stored);
        Assert.Equal(first.Value!.Id, stored.Id);
        Assert.Equal(("Bucle", "Loop bounds", MisconceptionState.Possible),
            (stored.Concept, stored.Description, stored.State));
        Assert.Equal(stored.FirstDetectedAt, stored.LastUpdatedAt);
        Assert.Equal(DateTimeKind.Utc, stored.FirstDetectedAt.Kind);
        Assert.Equal(new[] { stored.Id, second.Value!.Id },
            (await service.GetForStudentAsync(1)).Value!.Select(m => m.Id));
    }

    [Theory]
    [InlineData(0, "C", "D", ServiceStatus.Invalid)]
    [InlineData(1, " ", "D", ServiceStatus.Invalid)]
    [InlineData(1, "C", null, ServiceStatus.Invalid)]
    [InlineData(1, "C\0", "D", ServiceStatus.Invalid)]
    [InlineData(1, "C", "D\0", ServiceStatus.Invalid)]
    [InlineData(2, "C", "D", ServiceStatus.NotFound)]
    public async Task InvalidRegistrationDoesNotWrite(int studentId, string concept, string? description,
        ServiceStatus expected)
    {
        using var db = TestDatabase.Create();
        db.Students.Add(new Student { Id = 1 });
        await db.SaveChangesAsync();
        var service = new MisconceptionService(new(db), new(db));
        var request = new CreateMisconceptionRequest { Concept = concept, Description = description! };

        Assert.Equal(expected, (await service.CreateAsync(studentId, request)).Status);
        Assert.Empty(db.Misconceptions);
    }

    [Fact]
    public async Task RejectsOverlongConceptAndDistinguishesMissingStudentFromInvalidId()
    {
        using var db = TestDatabase.Create();
        var service = new MisconceptionService(new(db), new(db));
        var request = new CreateMisconceptionRequest { Concept = new string('x', 257), Description = "D" };

        Assert.Equal(ServiceStatus.Invalid, (await service.CreateAsync(1, request)).Status);
        Assert.Equal(ServiceStatus.Invalid, (await service.GetForStudentAsync(-1)).Status);
        Assert.Equal(ServiceStatus.NotFound, (await service.GetForStudentAsync(1)).Status);
    }
}
