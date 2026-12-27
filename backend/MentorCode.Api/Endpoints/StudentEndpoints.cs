using MentorCode.Api.DTOs;
using MentorCode.Api.Services;

namespace MentorCode.Api.Endpoints;

public static class StudentEndpoints
{
    public static void MapStudentEndpoints(
        this WebApplication app)
    {
        var group = app.MapGroup("/api/students");

        group.MapGet("/", async (StudentService service) =>
        {
            var students = await service.GetAllAsync();

            return Results.Ok(students);
        }).RequireAuthorization(StudentAccess.AdminPolicy);

        group.MapGet("/{id:int}", async (
            int id, StudentService service) =>
        {
            var student = await service.GetByIdAsync(id);

            if (student == null)
            {
                return Results.NotFound();
            }

            return Results.Ok(student);
        }).ForOwner(StudentResource.Profile, "id");

        group.MapPost("/", async (
            StudentRequest request,
            StudentService service) =>
        {
            var result = await service.CreateAsync(request);

            return ToHttpResult(result, created: true);
        }).RequireAuthorization(StudentAccess.AdminPolicy);

        group.MapPut("/{id:int}", async (
            int id,
            StudentRequest request,
            StudentService service) =>
        {
            var result =
                await service.UpdateAsync(id, request);

            return ToHttpResult(result);
        }).ForOwner(StudentResource.Profile, "id");

        group.MapDelete("/{id:int}", async (
            int id, StudentService service) =>
        {
            var result = await service.DeleteAsync(id);

            if (result.Status == StudentStatus.Success)
            {
                return Results.NoContent();
            }

            return ToHttpResult(result);
        }).RequireAuthorization(StudentAccess.AdminPolicy);
    }

    private static IResult ToHttpResult(
        StudentResult result, bool created = false)
    {
        return result.Status switch
        {
            StudentStatus.Success when created =>
                Results.Created(
                    $"/api/students/{result.Student!.Id}",
                    result.Student
                ),

            StudentStatus.Success =>
                Results.Ok(result.Student),

            StudentStatus.Invalid =>
                Results.BadRequest(new
                {
                    error = result.Error
                }),

            StudentStatus.NotFound =>
                Results.NotFound(new
                {
                    error = result.Error
                }),

            StudentStatus.Conflict =>
                Results.Conflict(new
                {
                    error = result.Error
                }),

            _ => Results.StatusCode(500)
        };
    }
}
