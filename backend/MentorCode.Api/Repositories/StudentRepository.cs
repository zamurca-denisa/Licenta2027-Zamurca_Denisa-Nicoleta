using Microsoft.EntityFrameworkCore;
using MentorCode.Api.Data;
using MentorCode.Api.Models;

namespace MentorCode.Api.Repositories;

public class StudentRepository
{
    private readonly MentorCodeDbContext db;

    public StudentRepository(MentorCodeDbContext db)
    {
        this.db = db;
    }

    public async Task<List<Student>> GetAllAsync()
    {
        return await db.Students
            .AsNoTracking()
            .OrderBy(s => s.Id)
            .ToListAsync();
    }

    public async Task<Student?> GetByIdAsync(int id)
    {
        return await db.Students
            .FirstOrDefaultAsync(s => s.Id == id);
    }

    public async Task AddAsync(Student student)
    {
        db.Students.Add(student);

        await db.SaveChangesAsync();
    }

    public async Task UpdateAsync(Student student)
    {
        db.Students.Update(student);

        await db.SaveChangesAsync();
    }

    public async Task DeleteAsync(Student student)
    {
        db.Students.Remove(student);

        await db.SaveChangesAsync();
    }
}