using MentorCode.Api.Data;
using MentorCode.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace MentorCode.Api.Repositories;

public class ProblemRepository(MentorCodeDbContext db)
{
    public Task<List<Problem>> GetAllAsync(string? difficulty, string? concept)
    {
        var query = db.Problems.AsNoTracking();
        if (difficulty != null)
        {
            query = query.Where(p => p.Difficulty == difficulty);
        }

        if (concept != null)
        {
            query = query.Where(p => p.Concept == concept);
        }

        return query.OrderBy(p => p.Id).ToListAsync();
    }

    public Task<Problem?> GetByIdAsync(int id)
    {
        return db.Problems.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id);
    }

    public async Task AddAsync(Problem problem)
    {
        db.Problems.Add(problem);
        await db.SaveChangesAsync();
    }

    public ValueTask<Problem?> FindForWriteAsync(int id)
    {
        return db.Problems.FindAsync(id);
    }

    public Task SaveChangesAsync()
    {
        return db.SaveChangesAsync();
    }

    public async Task DeleteAsync(Problem problem)
    {
        db.Problems.Remove(problem);
        await db.SaveChangesAsync();
    }
}
