using MentorCode.Api.DTOs;
using MentorCode.Api.Models;
using MentorCode.Api.Repositories;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Microsoft.Extensions.Options;
using MentorCode.Api.Services.CodeEvaluation;

namespace MentorCode.Api.Services;

public class SubmissionService(SubmissionRepository repository, IOptions<AutomaticEvaluationOptions>? automatic = null)
{
    private const string InvalidIds = "Student and problem IDs must be positive.";

    private async Task<string?> FindMissingParentAsync(int? studentId, int? problemId)
    {
        if (studentId.HasValue && !await repository.StudentExistsAsync(studentId.Value))
        {
            return "Student not found.";
        }

        if (problemId.HasValue && !await repository.ProblemExistsAsync(problemId.Value))
        {
            return "Problem not found.";
        }

        return null;
    }

    public async Task<ServiceResult<Submission>> CreateAsync(CreateSubmissionRequest request, CancellationToken token = default)
    {
        if (request.StudentId <= 0 || request.ProblemId <= 0)
        {
            return new(ServiceStatus.Invalid, Error: InvalidIds);
        }

        if (string.IsNullOrWhiteSpace(request.Code))
        {
            return new(ServiceStatus.Invalid, Error: "Source code is required.");
        }

        if (string.IsNullOrWhiteSpace(request.Language))
        {
            return new(ServiceStatus.Invalid, Error: "Programming language is required.");
        }

        if (request.Code.Contains('\0') || request.Language.Contains('\0'))
        {
            return new(ServiceStatus.Invalid, Error: "Text fields cannot contain a null character.");
        }

        var error = await FindMissingParentAsync(request.StudentId, request.ProblemId);
        if (error != null) return new(ServiceStatus.NotFound, Error: error);

        var submission = new Submission
        {
            StudentId = request.StudentId,
            ProblemId = request.ProblemId,
            Code = request.Code,
            Language = request.Language.Trim()
        };

        try
        {
            if (automatic?.Value is { Enabled: true } options)
            {
                if (!await repository.TryEnqueueAsync(submission, options.Capacity, token))
                    return new(ServiceStatus.Unavailable, Error: "Evaluation queue is full.");
            }
            else await repository.AddAsync(submission);
            return new(ServiceStatus.Success, submission);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.ForeignKeyViolation })
        {
            // A parent may have been deleted after the existence checks.
            return new(ServiceStatus.NotFound, Error: "Student or problem no longer exists.");
        }
    }

    public async Task<ServiceResult<Submission>> GetByIdAsync(int id)
    {
        if (id <= 0) return new(ServiceStatus.Invalid, Error: "Submission ID must be positive.");

        var submission = await repository.GetByIdAsync(id);
        return submission == null
            ? new(ServiceStatus.NotFound, Error: "Submission not found.")
            : new(ServiceStatus.Success, submission);
    }

    public async Task<ServiceResult<List<Submission>>> GetHistoryAsync(int? studentId, int? problemId)
    {
        if (studentId == null && problemId == null)
        {
            return new(ServiceStatus.Invalid, Error: "A student or problem ID is required.");
        }

        if (studentId <= 0 || problemId <= 0) return new(ServiceStatus.Invalid, Error: InvalidIds);

        var error = await FindMissingParentAsync(studentId, problemId);
        if (error != null) return new(ServiceStatus.NotFound, Error: error);

        var history = await repository.GetHistoryAsync(studentId, problemId);
        return new(ServiceStatus.Success, history);
    }
}
