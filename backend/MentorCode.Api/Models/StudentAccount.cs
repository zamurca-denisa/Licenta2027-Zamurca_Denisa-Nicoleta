using Microsoft.AspNetCore.Identity;

namespace MentorCode.Api.Models;

public class StudentAccount : IdentityUser
{
    public int StudentId { get; set; }
    public Student Student { get; set; } = null!;
}
