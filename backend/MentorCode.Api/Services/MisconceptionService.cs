using MentorCode.Api.DTOs;
using MentorCode.Api.Models;
using MentorCode.Api.Repositories;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace MentorCode.Api.Services;

public class MisconceptionService(MisconceptionRepository repository, StudentRepository students)
{
    private const string InvalidId = "Student ID must be positive.";
    private const string Duplicate = "This student already has a misconception for this concept.";

    public async Task<ServiceResult<Misconception>> CreateAsync(int studentId, CreateMisconceptionRequest request)
    {
        if (studentId <= 0) return new(ServiceStatus.Invalid, Error: InvalidId);
        if (string.IsNullOrWhiteSpace(request.Concept))
            return new(ServiceStatus.Invalid, Error: "Concept is required.");
        if (string.IsNullOrWhiteSpace(request.Description))
            return new(ServiceStatus.Invalid, Error: "Description is required.");
        if (request.Concept.Contains('\0') || request.Description.Contains('\0'))
            return new(ServiceStatus.Invalid, Error: "Text fields cannot contain a null character.");

        var concept = request.Concept.Trim();
        if (concept.Length > 256)
            return new(ServiceStatus.Invalid, Error: "Concept must be at most 256 characters.");
        if (await students.GetByIdAsync(studentId) == null)
            return new(ServiceStatus.NotFound, Error: "Student not found.");
        if (await repository.FindByConceptAsync(studentId, concept) != null)
            return new(ServiceStatus.Conflict, Error: Duplicate);

        var now = DateTime.UtcNow;
        var misconception = new Misconception
        {
            StudentId = studentId,
            Concept = concept,
            Description = request.Description.Trim(),
            FirstDetectedAt = now,
            LastUpdatedAt = now
        };
        try
        {
            await repository.AddAsync(misconception);
            return new(ServiceStatus.Success, misconception);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "IX_Misconceptions_StudentId_Concept" })
        {
            return new(ServiceStatus.Conflict, Error: Duplicate);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.ForeignKeyViolation })
        {
            return new(ServiceStatus.NotFound, Error: "Student not found.");
        }
    }

    public async Task<ServiceResult<List<Misconception>>> GetForStudentAsync(int studentId)
    {
        if (studentId <= 0) return new(ServiceStatus.Invalid, Error: InvalidId);
        if (await students.GetByIdAsync(studentId) == null)
            return new(ServiceStatus.NotFound, Error: "Student not found.");

        return new(ServiceStatus.Success, await repository.GetForStudentAsync(studentId));
    }
}
