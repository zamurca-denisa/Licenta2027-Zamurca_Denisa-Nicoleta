using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using MentorCode.Api.Models;

namespace MentorCode.Api.Data;

public class MentorCodeDbContext : IdentityUserContext<StudentAccount>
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
        modelBuilder.Entity<StudentAccount>().HasOne(a => a.Student).WithOne()
            .HasForeignKey<StudentAccount>(a => a.StudentId).OnDelete(DeleteBehavior.Restrict);

        modelBuilder.HasCollation("concept_case_insensitive", locale: "und-u-ks-level2",
            provider: "icu", deterministic: false);

        modelBuilder.Entity<Misconception>()
            .Property(m => m.Concept)
            .UseCollation("concept_case_insensitive")
            .Metadata.SetValueComparer(new CaseInsensitiveValueComparer());

        modelBuilder.Entity<Misconception>()
            .HasIndex(m => new { m.StudentId, m.Concept })
            .IsUnique();

        modelBuilder.Entity<MisconceptionEvidence>()
            .HasIndex(e => new { e.MisconceptionId, e.SubmissionId })
            .IsUnique();

        modelBuilder.Entity<MisconceptionEvidence>()
            .ToTable(t => t.HasCheckConstraint("CK_MisconceptionEvidence_Confidence",
                "\"Confidence\" BETWEEN 0 AND 1"));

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
