using System.Windows;
using MiniLabMonitoring.Helpers;
using MiniLabMonitoring.Services;

namespace MiniLabMonitoring.Views;

// [OOP: Structure] UI ONLY: shows four read-only lists by calling four services.
public partial class LaboratoryDetailsWindow : Window
{
    private readonly int _labId;

    public LaboratoryDetailsWindow(int labId, string name)
    {
        InitializeComponent();
        _labId = labId;
        txtTitle.Text = name;
        Title = $"{name} - details";
        foreach (var g in new[] { gridEquipment, gridSchedule, gridReports, gridMaintenance }) GridHelper.Configure(g);
        Loaded += async (s, e) => await LoadAsync();
    }

    private async Task LoadAsync()
    {
        var user = Session.CurrentUser!;
        var eq = await UiHelper.TryGetAsync(() => new EquipmentService().SearchAsync(null, null, _labId));
        if (eq != null) GridHelper.Bind(gridEquipment, eq);

        if (user.HasPermission(Permission.ViewSchedules))
        {
            var sc = await UiHelper.TryGetAsync(() => new ScheduleService().SearchAsync(_labId, null, null, null, null));
            if (sc != null) GridHelper.Bind(gridSchedule, sc);
        }
        if (user.HasPermission(Permission.ViewReports))
        {
            var rp = await UiHelper.TryGetAsync(() => new ReportService().SearchAsync(null, null, null, _labId));
            if (rp != null) GridHelper.Bind(gridReports, rp);
        }
        if (user.HasPermission(Permission.ViewMaintenance))
        {
            var mt = await UiHelper.TryGetAsync(() => new MaintenanceService().SearchAsync(null, _labId, null, null));
            if (mt != null) GridHelper.Bind(gridMaintenance, mt);
        }
    }
}
