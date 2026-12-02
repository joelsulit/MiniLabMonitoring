using System.Data;
using MiniLabMonitoring.Helpers;
using MiniLabMonitoring.Repositories;

namespace MiniLabMonitoring.Services;

// [OOP: Structure] SERVICE LAYER: only an administrator may read the activity log (permission check), then it delegates to the repository.
public class ActivityLogService
{
    private readonly ActivityLogRepository _repo = new();

    public Task<DataTable> SearchAsync(string? q, DateOnly? fromDate, DateOnly? to, int? userId)
    {
        PermissionHelper.Require(Permission.ViewActivityLogs);
        return _repo.SearchAsync(UiHelper.Like(q), fromDate, to, userId);
    }
}
