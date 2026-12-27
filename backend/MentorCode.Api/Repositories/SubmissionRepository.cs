using MentorCode.Api.Data;
using MentorCode.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace MentorCode.Api.Repositories;

public class SubmissionRepository(MentorCodeDbContext db)
{
    public Task<bool> StudentExistsAsync(int id)
    {
        return db.Students.AnyAsync(student => student.Id == id);
    }

    public Task<bool> ProblemExistsAsync(int id)
    {
        return db.Problems.AnyAsync(problem => problem.Id == id);
    }

    public async Task AddAsync(Submission submission)
    {
        db.Submissions.Add(submission);
        await db.SaveChangesAsync();
    }

    public Task<Submission?> GetByIdAsync(int id)
    {
        return db.Submissions.AsNoTracking().FirstOrDefaultAsync(s => s.Id == id);
    }

    public Task<List<Submission>> GetForStateCalculationAsync(int studentId, int[] submissionIds) =>
        db.Submissions.AsNoTracking()
            .Where(s => s.StudentId == studentId && submissionIds.Contains(s.Id))
            .Select(s => new Submission
            {
                Id = s.Id, StudentId = s.StudentId, ProblemId = s.ProblemId, SubmittedAt = s.SubmittedAt
            })
            .ToListAsync();

    public Task<List<Submission>> GetHistoryAsync(int? studentId, int? problemId)
    {
        var query = db.Submissions.AsNoTracking();
        if (studentId.HasValue)
        {
            query = query.Where(s => s.StudentId == studentId.Value);
        }

        if (problemId.HasValue)
        {
            query = query.Where(s => s.ProblemId == problemId.Value);
        }

        return query.OrderBy(s => s.SubmittedAt).ThenBy(s => s.Id).ToListAsync();
    }
}
