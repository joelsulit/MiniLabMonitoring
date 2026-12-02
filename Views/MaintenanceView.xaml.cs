using System.Windows;
using System.Windows.Controls;
using MiniLabMonitoring.Helpers;
using MiniLabMonitoring.Models;
using MiniLabMonitoring.Services;

namespace MiniLabMonitoring.Views;

// [OOP: Structure] UI ONLY: creates a MaintenanceRecord object and calls MaintenanceService; the rules live in MaintenanceRecord.
/// <summary>Used twice: "Maintenance Records" (can add/update) and "Maintenance History" (read-only).</summary>
public partial class MaintenanceView : UserControl
{
    private readonly MaintenanceService _service = new();
    private readonly EquipmentService _equipment = new();
    private readonly LaboratoryService _labs = new();
    private readonly bool _historyOnly;

    public MaintenanceView(bool historyOnly)
    {
        InitializeComponent();
        _historyOnly = historyOnly;
        txtTitle.Text = historyOnly ? "Maintenance History" : "Maintenance Records";
        txtSubtitle.Text = historyOnly
            ? "Read-only list of every inspection, repair, cleaning and replacement that has been recorded."
            : "Record inspections and repairs, link them to a technical report, and follow their progress. Completed records are locked. Each laboratory has its own table: use the tabs.";
        GridHelper.Configure(grid);
        // kept out of the table so it fits next to the details panel; every one of them is shown in that panel
        grid.DetailOnlyColumns = new[] { "Equipment", "Assigned To", "Report", "Cost", "Completed", "Result" };
        bool manage = !historyOnly && Session.CurrentUser!.HasPermission(Permission.ManageMaintenance);
        btnNew.Visibility = btnProgress.Visibility = manage ? Visibility.Visible : Visibility.Collapsed;
        Loaded += async (s, e) => await InitAsync();
    }

    private async Task InitAsync()
    {
        await UiHelper.TryAsync(async () => UiHelper.FillLookup(cboLab, await _labs.GetLookupAsync(), "All laboratories"));
        UiHelper.FillStrings(cboType, MaintenanceRecord.Types, "Any type");
        UiHelper.FillStrings(cboStatus, MaintenanceRecord.Statuses, "Any status");
        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        var table = await UiHelper.TryGetAsync(() => _service.SearchAsync(txtSearch.Text, UiHelper.Selected(cboLab),
            UiHelper.SelectedText(cboType), UiHelper.SelectedText(cboStatus)));
        if (table == null) return;
        GridHelper.Bind(grid, table);
        txtCount.Text = $"{table.Rows.Count} record(s)";
    }

    private async void Search_Click(object sender, RoutedEventArgs e) => await LoadAsync();

    private async void Clear_Click(object sender, RoutedEventArgs e)
    {
        txtSearch.Clear();
        cboLab.SelectedIndex = 0; cboType.SelectedIndex = 0; cboStatus.SelectedIndex = 0;
        await LoadAsync();
    }

    private async void New_Click(object sender, RoutedEventArgs e)
    {
        var data = await UiHelper.TryGetAsync(async () => (
            Equipment: await _equipment.GetEquipmentLookupAsync(),
            Techs: await _service.GetTechnicianLookupAsync(),
            Reports: await _service.GetOpenReportLookupAsync()));
        if (data.Equipment == null) return;
        if (data.Equipment.Count == 0) { UiHelper.Info("There is no equipment to maintain yet."); return; }

        int? defaultTech = Session.CurrentUser is VitsOfficer t && data.Techs.Any(x => x.Id == t.UserId) ? t.UserId : null;
        var fields = new List<FieldSpec>
        {
            FieldSpec.Heading("The job"),
            FieldSpec.Combo("eq", "Equipment", data.Equipment, null, true),
            FieldSpec.Choice("type", "Maintenance type", MaintenanceRecord.Types, "Inspection", true),
            FieldSpec.Combo("tech", "Assigned VITS officer", data.Techs, defaultTech, false, true),
            FieldSpec.Combo("rep", "Linked technical report (optional)", data.Reports, null, false, true),
            FieldSpec.Choice("status", "Status", MaintenanceRecord.Statuses, "In Progress", true),
            FieldSpec.Heading("What was done"),
            FieldSpec.Multi("desc", "Description (what was found / what will be done)", null, true),
            FieldSpec.Multi("act", "Action taken"),
            FieldSpec.Text("result", "Result"),
            FieldSpec.Text("cost", "Cost (PHP)", "0"),
            FieldSpec.Heading("Update the equipment afterwards (optional)"),
            FieldSpec.Choice("cond", "Set physical condition afterwards", EquipmentStatus.Conditions, null, false, true),
            FieldSpec.Choice("avail", "Set availability afterwards", EquipmentStatus.Availabilities, null, false, true)
        };
        if (FormDialog.Show(this, "Record Maintenance", fields, async v =>
        {
            // [OOP: Constructor] Builds and validates a new MaintenanceRecord; the rules run inside the class, not in this click handler.
            var record = new MaintenanceRecord(v.Int("eq") ?? 0, v.Str("type") ?? "Inspection", v.Str("status") ?? "In Progress", v.Str("desc") ?? "")
            {
                TechnicianId = v.Int("tech"),
                ReportId = v.Int("rep"),
                ActionTaken = ValidationHelper.Optional(v.Str("act"), "Action taken", 4000),
                Result = ValidationHelper.Optional(v.Str("result"), "Result", 500),
                Cost = ValidationHelper.ParseMoney(v.Str("cost"), "Cost") ?? 0
            };
            await _service.CreateAsync(record, v.Str("cond"), v.Str("avail"));
        }, "Save", "Linking a report moves it to In Progress. Equipment status is only changed if you choose a value below.")) await LoadAsync();
    }

    private async void Progress_Click(object sender, RoutedEventArgs e)
    {
        int? id = GridHelper.SelectedId(grid);
        if (id == null) { UiHelper.Info("Select a maintenance record first."); return; }
        var record = await UiHelper.TryGetAsync(() => _service.GetAsync(id.Value));
        if (record == null) return;
        if (record.MaintenanceStatus is "Completed" or "Cancelled") { UiHelper.Info($"This record is already {record.MaintenanceStatus.ToLowerInvariant()}."); return; }

        var fields = new[]
        {
            FieldSpec.Heading("Progress"),
            FieldSpec.Choice("status", "Status", MaintenanceRecord.Statuses, record.MaintenanceStatus, true),
            FieldSpec.Multi("act", "Action taken", record.ActionTaken),
            FieldSpec.Text("result", "Result (required when completed)", record.Result),
            FieldSpec.Text("cost", "Cost (PHP)", record.Cost.ToString("0.00")),
            FieldSpec.Heading("Update the equipment afterwards (optional)"),
            FieldSpec.Choice("cond", "Set physical condition afterwards", EquipmentStatus.Conditions, null, false, true),
            FieldSpec.Choice("avail", "Set availability afterwards", EquipmentStatus.Availabilities, null, false, true)
        };
        if (FormDialog.Show(this, $"Update Progress - record #{id}", fields, async v =>
        {
            await _service.UpdateProgressAsync(id.Value, v.Str("status") ?? record.MaintenanceStatus, v.Str("act"), v.Str("result"),
                ValidationHelper.ParseMoney(v.Str("cost"), "Cost") ?? 0, v.Str("cond"), v.Str("avail"));
        })) await LoadAsync();
    }
}
