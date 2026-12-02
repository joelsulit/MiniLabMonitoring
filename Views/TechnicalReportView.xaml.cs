using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using MiniLabMonitoring.Helpers;
using MiniLabMonitoring.Models;
using MiniLabMonitoring.Services;

namespace MiniLabMonitoring.Views;

// [OOP: Structure] UI ONLY: creates a TechnicalReport object, calls ReportService; the workflow rules live in the TechnicalReport class.
public partial class TechnicalReportView : UserControl
{
    private readonly ReportService _service = new();
    private readonly EquipmentService _equipment = new();
    private readonly LaboratoryService _labs = new();

    public TechnicalReportView()
    {
        InitializeComponent();
        GridHelper.Configure(grid);
        // kept out of the table so it fits next to the details panel; every one of them is shown in that panel
        grid.DetailOnlyColumns = new[] { "Equipment", "Assigned To", "Reported By" };
        GridHelper.TintRows(grid, "Priority", p => p == "Critical" ? (Brush)FindResource("WarnRowBrush") : null);
        var user = Session.CurrentUser!;
        btnNew.Visibility = user.HasPermission(Permission.SubmitReports) ? Visibility.Visible : Visibility.Collapsed;
        btnAssign.Visibility = btnStatus.Visibility = user.HasPermission(Permission.ManageReports) ? Visibility.Visible : Visibility.Collapsed;
        Loaded += async (s, e) => await InitAsync();
    }

    private async Task InitAsync()
    {
        await UiHelper.TryAsync(async () => UiHelper.FillLookup(cboLab, await _labs.GetLookupAsync(), "All laboratories"));
        UiHelper.FillStrings(cboStatus, TechnicalReport.Statuses, "Any status");
        UiHelper.FillStrings(cboPriority, TechnicalReport.Priorities, "Any priority");
        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        var table = await UiHelper.TryGetAsync(() => _service.SearchAsync(txtSearch.Text, UiHelper.SelectedText(cboStatus),
            UiHelper.SelectedText(cboPriority), UiHelper.Selected(cboLab)));
        if (table == null) return;
        GridHelper.Bind(grid, table);
        txtCount.Text = $"{table.Rows.Count} report(s)";
    }

    private async void Search_Click(object sender, RoutedEventArgs e) => await LoadAsync();

    private async void Clear_Click(object sender, RoutedEventArgs e)
    {
        txtSearch.Clear();
        cboLab.SelectedIndex = 0; cboStatus.SelectedIndex = 0; cboPriority.SelectedIndex = 0;
        await LoadAsync();
    }

    // Steps 1-4 of the technical reporting workflow: pick equipment, the laboratory is found automatically, submit.
    private async void New_Click(object sender, RoutedEventArgs e)
    {
        var items = await UiHelper.TryGetAsync(() => _equipment.GetEquipmentLookupAsync());
        if (items == null) return;
        if (items.Count == 0) { UiHelper.Info("There is no equipment in your laboratories yet."); return; }

        var fields = new[]
        {
            FieldSpec.Heading("Affected equipment"),
            FieldSpec.Combo("eq", "Equipment", items, null, true),
            FieldSpec.Heading("The problem"),
            FieldSpec.Text("title", "Issue title", null, true),
            FieldSpec.Multi("desc", "Issue description", null, true),
            FieldSpec.Choice("prio", "Priority", TechnicalReport.Priorities, "Medium", true),
            FieldSpec.Heading("Evidence"),
            FieldSpec.FilePicker("photo", "Supporting photograph (optional, max 5 MB)")
        };
        if (FormDialog.Show(this, "Submit Technical Report", fields, async v =>
        {
            // [OOP: Constructor] The 'new report' constructor builds and validates the object. Then the click handler only calls the service.
            var report = new TechnicalReport(v.Int("eq") ?? 0, v.Str("title") ?? "", v.Str("desc") ?? "", v.Str("prio") ?? "Medium");
            await _service.SubmitAsync(report, v.Str("photo"));
        }, "Submit", "The laboratory is identified automatically from the selected equipment.")) await LoadAsync();
    }

    private void Details_Click(object sender, RoutedEventArgs e)
    {
        int? id = GridHelper.SelectedId(grid);
        if (id == null) { UiHelper.Info("Select a report first."); return; }
        new ReportDetailsWindow(id.Value) { Owner = Window.GetWindow(this) }.ShowDialog();
    }

    private async void Assign_Click(object sender, RoutedEventArgs e)
    {
        int? id = GridHelper.SelectedId(grid);
        if (id == null) { UiHelper.Info("Select a report first."); return; }
        var techs = await UiHelper.TryGetAsync(() => _service.GetTechnicianLookupAsync());
        if (techs == null) return;
        if (techs.Count == 0) { UiHelper.Info("There is no active VITS officer yet. Ask the administrator to activate one."); return; }
        if (FormDialog.Show(this, "Assign VITS Officer", new[] { FieldSpec.Combo("tech", "VITS officer", techs, null, true) }, async v =>
        {
            await _service.AssignTechnicianAsync(id.Value, v.Int("tech")!.Value);
        }, "Assign")) await LoadAsync();
    }

    private async void Status_Click(object sender, RoutedEventArgs e)
    {
        int? id = GridHelper.SelectedId(grid);
        if (id == null) { UiHelper.Info("Select a report first."); return; }
        string current = GridHelper.SelectedValue(grid, "Status") ?? "";
        var next = TechnicalReport.NextStatuses(current);
        if (next.Count == 0) { UiHelper.Info($"This report is {current.ToLowerInvariant()} and can no longer change."); return; }

        var fields = new[]
        {
            FieldSpec.Choice("status", "New status", next, next[0], true),
            FieldSpec.Multi("notes", "Notes (required for Resolved and Rejected)")
        };
        if (FormDialog.Show(this, $"Change Status (now: {current})", fields, async v =>
        {
            await _service.ChangeStatusAsync(id.Value, v.Str("status")!, v.Str("notes"));
        }, "Save", "To resolve a report, first record and complete the maintenance work linked to it (Maintenance Records).")) await LoadAsync();
    }
}
