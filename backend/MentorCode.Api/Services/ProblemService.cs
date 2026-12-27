using MentorCode.Api.DTOs;
using MentorCode.Api.Models;
using MentorCode.Api.Repositories;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace MentorCode.Api.Services;

public class ProblemService(ProblemRepository repository)
{
    private const string DifficultyError = "Difficulty must be Easy, Medium or Hard.";

    private static string? NormalizeDifficulty(string? difficulty)
    {
        return difficulty?.Trim().ToLowerInvariant() switch
        {
            "easy" => "Easy",
            "medium" => "Medium",
            "hard" => "Hard",
            _ => null
        };
    }

    public async Task<ServiceResult<List<Problem>>> GetAllAsync(string? difficulty, string? concept)
    {
        var normalized = NormalizeDifficulty(difficulty);
        if (difficulty != null && normalized == null)
        {
            return new(ServiceStatus.Invalid, Error: DifficultyError);
        }

        if (concept != null && (string.IsNullOrWhiteSpace(concept) || concept.Contains('\0')))
        {
            return new(ServiceStatus.Invalid, Error: "Concept filter is invalid.");
        }

        var problems = await repository.GetAllAsync(normalized, concept?.Trim());
        return new(ServiceStatus.Success, problems);
    }

    public async Task<ServiceResult<Problem>> GetByIdAsync(int id)
    {
        var problem = await repository.GetByIdAsync(id);
        return problem == null
            ? new(ServiceStatus.NotFound, Error: "Problem not found.")
            : new(ServiceStatus.Success, problem);
    }

    private static string? ApplyRequest(Problem problem, ProblemRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Title)) return "Title is required.";
        if (string.IsNullOrWhiteSpace(request.Description)) return "Description is required.";
        if (string.IsNullOrWhiteSpace(request.Concept)) return "Concept is required.";

        var difficulty = NormalizeDifficulty(request.Difficulty);
        if (difficulty == null) return DifficultyError;

        if (request.Title.Contains('\0') || request.Description.Contains('\0') || request.Concept.Contains('\0'))
        {
            return "Text fields cannot contain a null character.";
        }

        problem.Title = request.Title.Trim();
        problem.Description = request.Description.Trim();
        problem.Difficulty = difficulty;
        problem.Concept = request.Concept.Trim();
        return null;
    }

    public async Task<ServiceResult<Problem>> CreateAsync(ProblemRequest request)
    {
        var problem = new Problem();
        var error = ApplyRequest(problem, request);
        if (error != null) return new(ServiceStatus.Invalid, Error: error);

        await repository.AddAsync(problem);
        return new(ServiceStatus.Success, problem);
    }

    public async Task<ServiceResult<Problem>> UpdateAsync(int id, ProblemRequest request)
    {
        var problem = await repository.FindForWriteAsync(id);
        if (problem == null) return new(ServiceStatus.NotFound, Error: "Problem not found.");

        var error = ApplyRequest(problem, request);
        if (error != null) return new(ServiceStatus.Invalid, Error: error);

        try
        {
            await repository.SaveChangesAsync();
            return new(ServiceStatus.Success, problem);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new(ServiceStatus.NotFound, Error: "Problem not found.");
        }
    }

    public async Task<ServiceResult<Problem>> DeleteAsync(int id)
    {
        var problem = await repository.FindForWriteAsync(id);
        if (problem == null) return new(ServiceStatus.NotFound, Error: "Problem not found.");

        try
        {
            await repository.DeleteAsync(problem);
            return new(ServiceStatus.Success);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new(ServiceStatus.NotFound, Error: "Problem not found.");
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.ForeignKeyViolation or PostgresErrorCodes.RestrictViolation })
        {
            return new(ServiceStatus.Conflict, Error: "Problem has associated submissions.");
        }
    }
}
