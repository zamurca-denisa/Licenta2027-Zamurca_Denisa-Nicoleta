using MentorCode.Api.Data;
using MentorCode.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace MentorCode.Api.Services;

public record SessionStudent(int StudentId, bool IsAdministrator)
{
    public bool CanSubmitFor(int requestedId) => IsAdministrator || requestedId == 0 || requestedId == StudentId;
}

public class StudentAccess(MentorCodeDbContext db, IHttpContextAccessor http, UserManager<StudentAccount> users)
{
    public const string AdminPolicy = "Administrator";
    public const string PrivilegeClaim = "mentorcode:privilege";
    private Task<SessionStudent?>? session;

    public Task<SessionStudent?> CurrentAsync()
    {
        var id = users.GetUserId(http.HttpContext!.User);
        return session ??= db.Users.Where(a => a.Id == id).Select(a => new SessionStudent(a.StudentId,
            db.UserClaims.Any(c => c.UserId == a.Id && c.ClaimType == PrivilegeClaim && c.ClaimValue == AdminPolicy)))
            .SingleOrDefaultAsync();
    }

    public Task<bool> OwnsSubmissionAsync(int id, int studentId) =>
        db.Submissions.AnyAsync(s => s.Id == id && s.StudentId == studentId);

    public Task<bool> OwnsMisconceptionAsync(int id, int studentId) =>
        db.Misconceptions.AnyAsync(m => m.Id == id && m.StudentId == studentId);
}
