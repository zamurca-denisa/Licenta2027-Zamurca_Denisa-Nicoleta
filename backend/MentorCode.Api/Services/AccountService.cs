using System.Net.Mail;
using MentorCode.Api.Data;
using MentorCode.Api.DTOs;
using MentorCode.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace MentorCode.Api.Services;

public class AccountService(MentorCodeDbContext db, UserManager<StudentAccount> users,
    SignInManager<StudentAccount> signIn)
{
    public async Task<ServiceResult<Student>> RegisterAsync(RegisterRequest request)
    {
        var email = request.Email?.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(request.FirstName) || string.IsNullOrWhiteSpace(request.LastName)
            || request.FirstName.Contains('\0') || request.LastName.Contains('\0')
            || string.IsNullOrEmpty(email) || email.Length > 254 || email.Contains('\0')
            || !MailAddress.TryCreate(email, out var address) || address.Address != email
            || string.IsNullOrEmpty(request.Password))
            return new(ServiceStatus.Invalid, Error: "Valid names, email and password are required.");

        if (await db.Students.AnyAsync(s => s.Email.ToLower() == email))
            return new(ServiceStatus.Conflict, Error: "Email already exists.");
        var profile = new Student { FirstName = request.FirstName.Trim(), LastName = request.LastName.Trim(), Email = email };
        // The EF Identity store inserts the entire new graph in one SaveChanges transaction.
        var account = new StudentAccount { Student = profile, UserName = Guid.NewGuid().ToString("N") };
        try
        {
            var result = await users.CreateAsync(account, request.Password);
            return result.Succeeded ? new(ServiceStatus.Success, profile)
                : new(ServiceStatus.Invalid, Error: string.Join(" ", result.Errors.Select(e => e.Description)));
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "IX_Students_Email" })
        {
            return new(ServiceStatus.Conflict, Error: "Email already exists.");
        }
    }

    public async Task<bool> LoginAsync(LoginRequest request)
    {
        var email = request.Email?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(email) || email.Contains('\0') || string.IsNullOrEmpty(request.Password)) return false;
        var account = await db.Users.SingleOrDefaultAsync(a => a.Student.Email == email);
        return account != null && (await signIn.PasswordSignInAsync(account, request.Password,
            isPersistent: false, lockoutOnFailure: true)).Succeeded;
    }

    public Task<Student?> ProfileAsync(System.Security.Claims.ClaimsPrincipal principal)
    {
        var id = users.GetUserId(principal);
        return db.Users.AsNoTracking().Where(a => a.Id == id).Select(a => a.Student).SingleOrDefaultAsync();
    }
}
