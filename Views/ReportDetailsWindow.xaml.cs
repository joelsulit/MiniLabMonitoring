using System.Diagnostics;
using System.Windows;
using MiniLabMonitoring.Helpers;
using MiniLabMonitoring.Services;

namespace MiniLabMonitoring.Views;

// [OOP: Structure] UI ONLY: read-only report details, history and attachments.
public partial class ReportDetailsWindow : Window
{
    private readonly int _reportId;
    private readonly ReportService _service = new();

    public ReportDetailsWindow(int reportId)
    {
        InitializeComponent();
        _reportId = reportId;
        foreach (var g in new[] { gridHistory, gridAttachments, gridMaintenance }) GridHelper.Configure(g);
        Loaded += async (s, e) => await LoadAsync();
    }

    private async Task LoadAsync()
    {
        var detail = await UiHelper.TryGetAsync(() => _service.GetDetailAsync(_reportId));
        if (detail == null || detail.Rows.Count == 0) return;
        txtTitle.Text = $"Report {detail.Rows[0]["Report"]}: {detail.Rows[0]["Issue"]}";
        UiHelper.FillDetails(infoPanel, detail.Rows[0], "Description", "Resolution Notes");

        var history = await UiHelper.TryGetAsync(() => _service.GetHistoryAsync(_reportId));
        if (history != null) GridHelper.Bind(gridHistory, history);
        var attachments = await UiHelper.TryGetAsync(() => _service.GetAttachmentsAsync(_reportId));
        if (attachments != null) GridHelper.Bind(gridAttachments, attachments);

        if (Session.CurrentUser!.HasPermission(Permission.ViewMaintenance))
        {
            var work = await UiHelper.TryGetAsync(() => new MaintenanceService().SearchAsync(null, null, null, null, null, _reportId));
            if (work != null) GridHelper.Bind(gridMaintenance, work);
        }
    }

    private async void OpenAttachment_Click(object sender, RoutedEventArgs e)
    {
        int? id = GridHelper.SelectedId(gridAttachments);
        if (id == null) { UiHelper.Info("Select an attachment first."); return; }
        string? path = await UiHelper.TryGetAsync(() => _service.GetAttachmentPathAsync(id.Value));
        if (path == null) return;
        if (!File.Exists(path)) { UiHelper.Warn("The file is no longer on this computer."); return; }
        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }
}
