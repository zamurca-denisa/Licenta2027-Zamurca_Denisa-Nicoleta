using Microsoft.EntityFrameworkCore;
using MentorCode.Api.Models;

namespace MentorCode.Api.Data;

public class MentorCodeDbContext : DbContext
{
    public MentorCodeDbContext(
        DbContextOptions<MentorCodeDbContext> options)
        : base(options)
    {
    }

    public DbSet<Student> Students => Set<Student>();

    public DbSet<Problem> Problems => Set<Problem>();

    public DbSet<Submission> Submissions => Set<Submission>();

    public DbSet<Misconception> Misconceptions =>
        Set<Misconception>();

    public DbSet<MisconceptionHistory> MisconceptionHistories =>
        Set<MisconceptionHistory>();

    public DbSet<MisconceptionEvidence> MisconceptionEvidence =>
        Set<MisconceptionEvidence>();

    protected override void OnModelCreating(
        ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Submission>()
            .HasOne<Student>()
            .WithMany()
            .HasForeignKey(s => s.StudentId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Submission>()
            .HasOne<Problem>()
            .WithMany()
            .HasForeignKey(s => s.ProblemId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Misconception>()
            .HasOne<Student>()
            .WithMany()
            .HasForeignKey(m => m.StudentId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<MisconceptionHistory>()
            .HasOne<Misconception>()
            .WithMany()
            .HasForeignKey(h => h.MisconceptionId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<MisconceptionEvidence>()
            .HasOne<Misconception>()
            .WithMany()
            .HasForeignKey(e => e.MisconceptionId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<MisconceptionEvidence>()
            .HasOne<Submission>()
            .WithMany()
            .HasForeignKey(e => e.SubmissionId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Student>()
            .HasIndex(s => s.Email)
            .IsUnique();
    }
}    