using System.Net.Mail;
using Microsoft.EntityFrameworkCore;
using MentorCode.Api.DTOs;
using MentorCode.Api.Models;
using MentorCode.Api.Repositories;
using Npgsql;

namespace MentorCode.Api.Services;

public enum StudentStatus
{
    Success,
    Invalid,
    NotFound,
    Conflict
}

public record StudentResult(
    StudentStatus Status,
    Student? Student = null,
    string? Error = null
);

public class StudentService
{
    private readonly StudentRepository repository;

    public StudentService(StudentRepository repository)
    {
        this.repository = repository;
    }

    public async Task<List<Student>> GetAllAsync()
    {
        return await repository.GetAllAsync();
    }

    public async Task<Student?> GetByIdAsync(int id)
    {
        return await repository.GetByIdAsync(id);
    }

    private string? Validate(StudentRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.FirstName))
        {
            return "First name is required.";
        }

        if (string.IsNullOrWhiteSpace(request.LastName))
        {
            return "Last name is required.";
        }

        if (string.IsNullOrWhiteSpace(request.Email))
        {
            return "Email is required.";
        }

        if (!MailAddress.TryCreate(request.Email.Trim(), out _))
        {
            return "Email is invalid.";
        }

        return null;
    }

    public async Task<StudentResult> CreateAsync(
        StudentRequest request)
    {
        var error = Validate(request);

        if (error != null)
        {
            return new(StudentStatus.Invalid, Error: error);
        }

        var student = new Student
        {
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            Email = request.Email.Trim().ToLowerInvariant(),
            CreatedAt = DateTime.UtcNow
        };

        try
        {
            await repository.AddAsync(student);

            return new(StudentStatus.Success, student);
        }
        catch (DbUpdateException ex) when
            (ex.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation
            })
        {
            return new(
                StudentStatus.Conflict,
                Error: "Email already exists."
            );
        }
    }

    public async Task<StudentResult> UpdateAsync(
        int id, StudentRequest request)
    {
        var student = await repository.GetByIdAsync(id);

        if (student == null)
        {
            return new(
                StudentStatus.NotFound,
                Error: "Student not found."
            );
        }

        var error = Validate(request);

        if (error != null)
        {
            return new(StudentStatus.Invalid, Error: error);
        }

        if (!string.Equals(student.Email, request.Email.Trim(), StringComparison.OrdinalIgnoreCase)
            && await repository.HasAccountAsync(id))
            return new(StudentStatus.Conflict, Error: "Account email cannot be changed through this endpoint.");

        student.FirstName = request.FirstName.Trim();
        student.LastName = request.LastName.Trim();
        student.Email =
            request.Email.Trim().ToLowerInvariant();

        try
        {
            await repository.UpdateAsync(student);

            return new(StudentStatus.Success, student);
        }
        catch (DbUpdateException ex) when
            (ex.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation
            })
        {
            return new(
                StudentStatus.Conflict,
                Error: "Email already exists."
            );
        }
    }

    public async Task<StudentResult> DeleteAsync(int id)
    {
        var student = await repository.GetByIdAsync(id);

        if (student == null)
        {
            return new(
                StudentStatus.NotFound,
                Error: "Student not found."
            );
        }

        try
        {
            await repository.DeleteAsync(student);

            return new(StudentStatus.Success);
        }
        catch (DbUpdateException ex) when
            (ex.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.ForeignKeyViolation or PostgresErrorCodes.RestrictViolation
            })
        {
            return new(
                StudentStatus.Conflict,
                Error: "Student has associated records."
            );
        }
    }
}
