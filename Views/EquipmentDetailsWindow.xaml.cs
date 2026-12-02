using System.Windows;
using MiniLabMonitoring.Helpers;
using MiniLabMonitoring.Services;

namespace MiniLabMonitoring.Views;

// [OOP: Structure] UI ONLY: read-only details and history.
public partial class EquipmentDetailsWindow : Window
{
    private readonly int _equipmentId;

    public EquipmentDetailsWindow(int equipmentId)
    {
        InitializeComponent();
        _equipmentId = equipmentId;
        foreach (var g in new[] { gridHistory, gridReports, gridMaintenance }) GridHelper.Configure(g);
        Loaded += async (s, e) => await LoadAsync();
    }

    private async Task LoadAsync()
    {
        var service = new EquipmentService();
        var detail = await UiHelper.TryGetAsync(() => service.GetDetailAsync(_equipmentId));
        if (detail == null || detail.Rows.Count == 0) return;
        txtTitle.Text = $"{detail.Rows[0]["Asset Tag"]} - {detail.Rows[0]["Equipment"]}";
        UiHelper.FillDetails(infoPanel, detail.Rows[0], "Specifications", "Remarks");

        var history = await UiHelper.TryGetAsync(() => service.GetStatusHistoryAsync(_equipmentId));
        if (history != null) GridHelper.Bind(gridHistory, history);

        var user = Session.CurrentUser!;
        if (user.HasPermission(Permission.ViewReports))
        {
            var reports = await UiHelper.TryGetAsync(() => new ReportService().SearchAsync(null, null, null, null, _equipmentId));
            if (reports != null) GridHelper.Bind(gridReports, reports);
        }
        if (user.HasPermission(Permission.ViewMaintenance))
        {
            var maint = await UiHelper.TryGetAsync(() => new MaintenanceService().SearchAsync(null, null, null, null, _equipmentId));
            if (maint != null) GridHelper.Bind(gridMaintenance, maint);
        }
    }
}
