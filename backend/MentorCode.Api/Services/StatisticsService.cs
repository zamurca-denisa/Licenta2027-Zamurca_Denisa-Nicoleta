using MentorCode.Api.DTOs;
using MentorCode.Api.Repositories;

namespace MentorCode.Api.Services;

public class StatisticsService(StatisticsRepository repository)
{
    public async Task<ServiceResult<StudentStatistics>> GetStudentAsync(int id)
    {
        if (id <= 0) return new(ServiceStatus.Invalid, Error: "Student ID must be positive.");
        var statistics = await repository.GetStudentAsync(id);
        return statistics == null ? new(ServiceStatus.NotFound, Error: "Student not found.")
            : new(ServiceStatus.Success, statistics);
    }

    public async Task<ServiceResult<MisconceptionStatistics>> GetMisconceptionAsync(int id)
    {
        if (id <= 0) return new(ServiceStatus.Invalid, Error: "Misconception ID must be positive.");
        var statistics = await repository.GetMisconceptionAsync(id);
        return statistics == null ? new(ServiceStatus.NotFound, Error: "Misconception not found.")
            : new(ServiceStatus.Success, statistics);
    }
}
