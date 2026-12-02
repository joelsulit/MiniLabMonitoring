using System.Data;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using MiniLabMonitoring.Helpers;
using MiniLabMonitoring.Models;
using MiniLabMonitoring.Services;

namespace MiniLabMonitoring.Views;

// [OOP: Structure] UI ONLY: collects the schedule form, shows the conflict warning the service returns, and asks the administrator to confirm.
public partial class LaboratoryScheduleView : UserControl
{
    private readonly ScheduleService _service = new();
    private readonly LaboratoryService _labs = new();
    private bool _nowOnly;

    public LaboratoryScheduleView()
    {
        InitializeComponent();
        GridHelper.Configure(grid);
        GridHelper.TintRows(grid, "Review", text =>
            text.StartsWith("Overlap") && !text.Contains("reviewed") ? (Brush)FindResource("WarnRowBrush")
            : text.StartsWith("Check entry") && !text.Contains("reviewed") ? (Brush)FindResource("CheckRowBrush")
            : null);

        bool manage = Session.CurrentUser!.HasPermission(Permission.ManageSchedules);
        btnAdd.Visibility = btnEdit.Visibility = btnDelete.Visibility = btnReviewed.Visibility = manage ? Visibility.Visible : Visibility.Collapsed;
        Loaded += async (s, e) => await InitAsync();
    }

    private async Task InitAsync()
    {
        await UiHelper.TryAsync(async () =>
        {
            UiHelper.FillLookup(cboLab, await _labs.GetLookupAsync(), "All laboratories");
            UiHelper.FillStrings(cboDay, LaboratorySchedule.Days, "All days");
        });
        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        var table = await UiHelper.TryGetAsync(() => _service.SearchAsync(UiHelper.Selected(cboLab), UiHelper.SelectedText(cboDay),
            txtSection.Text, txtSubject.Text, txtProfessor.Text, _nowOnly));
        if (table == null) return;
        GridHelper.Bind(grid, table);
        txtCount.Text = _nowOnly
            ? $"{table.Rows.Count} class(es) planned for right now ({DateTime.Now:dddd h:mm tt})"
            : $"{table.Rows.Count} schedule(s)";
    }

    private async void Search_Click(object sender, RoutedEventArgs e) { _nowOnly = false; await LoadAsync(); }
    private async void Now_Click(object sender, RoutedEventArgs e) { _nowOnly = true; await LoadAsync(); }

    private async void Clear_Click(object sender, RoutedEventArgs e)
    {
        cboLab.SelectedIndex = 0;
        cboDay.SelectedIndex = 0;
        txtSection.Clear(); txtSubject.Clear(); txtProfessor.Clear();
        _nowOnly = false;
        await LoadAsync();
    }

    private async Task<List<FieldSpec>?> BuildFieldsAsync(LaboratorySchedule? s)
    {
        return await UiHelper.TryGetAsync(async () =>
        {
            var labs = await _labs.GetAllLookupAsync();
            var sections = await _service.GetSectionNamesAsync();
            var subjects = await _service.GetSubjectCodesAsync();
            var profs = await _service.GetProfessorNamesAsync();
            return new List<FieldSpec>
            {
                FieldSpec.Combo("lab", "Laboratory", labs, s?.LaboratoryId ?? UiHelper.Selected(cboLab), true),
                FieldSpec.Choice("day", "Day of week", LaboratorySchedule.Days, s?.DayOfWeek ?? UiHelper.SelectedText(cboDay), true),
                FieldSpec.Editable("section", "Section (e.g. BSIT 2-14)", sections, s?.SectionName, true),
                FieldSpec.Editable("subject", "Subject code", subjects, s?.SubjectCode, true),
                FieldSpec.Editable("prof", "Professor (LAST, FIRST)", profs, s?.ProfessorName, true),
                FieldSpec.Text("start", "Start time (e.g. 7:00 AM)", s == null ? null : ValidationHelper.FormatTime(s.StartTime), true),
                FieldSpec.Text("end", "End time (e.g. 11:00 AM)", s == null ? null : ValidationHelper.FormatTime(s.EndTime), true)
            };
        });
    }

    private static LaboratorySchedule ToModel(Dictionary<string, object?> v, int id) => new()
    {
        ScheduleId = id,
        LaboratoryId = v.Int("lab") ?? 0,
        DayOfWeek = v.Str("day") ?? "",
        SectionName = v.Str("section") ?? "",
        SubjectCode = v.Str("subject") ?? "",
        ProfessorName = v.Str("prof") ?? "",
        StartTime = ValidationHelper.ParseTime(v.Str("start"), "Start time"),
        EndTime = ValidationHelper.ParseTime(v.Str("end"), "End time")
    };

    // Step 4-7 of the scheduling workflow: check, show the warning, let the administrator decide, then save.
    private async Task<bool> ConfirmConflictsAsync(LaboratorySchedule model)
    {
        // [OOP: Structure] The view does NOT decide what a conflict is. It asks the service (which uses LaboratorySchedule.OverlapsWith)
        // and only shows the warning.
        var conflicts = await _service.FindConflictsAsync(model);
        if (conflicts.Rows.Count == 0) return true;
        var lines = conflicts.Rows.Cast<DataRow>().Take(6)
            .Select(r => $"  - {r["Section"]} {r["Subject"]} ({r["Start"]} - {r["End"]})");
        string message = $"This schedule overlaps {conflicts.Rows.Count} existing schedule(s) in {conflicts.Rows[0]["Laboratory"]} on {model.DayOfWeek}:\n\n"
                         + string.Join("\n", lines) + "\n\nSave it anyway? (Existing schedules are never changed automatically.)";
        return UiHelper.Confirm(message);
    }

    private async void Add_Click(object sender, RoutedEventArgs e)
    {
        var fields = await BuildFieldsAsync(null);
        if (fields == null) return;
        if (FormDialog.Show(this, "Add Schedule", fields, async v =>
        {
            var model = ToModel(v, 0);
            if (!await ConfirmConflictsAsync(model)) return false;
            await _service.AddAsync(model);
            return true;
        })) await LoadAsync();
    }

    private async void Edit_Click(object sender, RoutedEventArgs e)
    {
        int? id = GridHelper.SelectedId(grid);
        if (id == null) { UiHelper.Info("Select a schedule first."); return; }
        var current = await UiHelper.TryGetAsync(() => _service.GetAsync(id.Value));
        var fields = current == null ? null : await BuildFieldsAsync(current);
        if (current == null || fields == null) return;
        if (FormDialog.Show(this, "Edit Schedule", fields, async v =>
        {
            var model = ToModel(v, id.Value);
            if (!await ConfirmConflictsAsync(model)) return false;
            await _service.UpdateAsync(model);
            return true;
        })) await LoadAsync();
    }

    private async void Delete_Click(object sender, RoutedEventArgs e)
    {
        int? id = GridHelper.SelectedId(grid);
        if (id == null) { UiHelper.Info("Select a schedule first."); return; }
        string what = $"{GridHelper.SelectedValue(grid, "Section")} {GridHelper.SelectedValue(grid, "Subject")} " +
                      $"({GridHelper.SelectedValue(grid, "Day")} {GridHelper.SelectedValue(grid, "Start")})";
        if (!UiHelper.Confirm($"Delete this schedule?\n\n{what}\n\nThis cannot be undone.")) return;
        if (await UiHelper.TryAsync(() => _service.DeleteAsync(id.Value))) await LoadAsync();
    }

    private async void Reviewed_Click(object sender, RoutedEventArgs e)
    {
        int? id = GridHelper.SelectedId(grid);
        if (id == null) { UiHelper.Info("Select a schedule first."); return; }
        if (string.IsNullOrEmpty(GridHelper.SelectedValue(grid, "Review"))) { UiHelper.Info("This schedule has no warning to review."); return; }
        if (await UiHelper.TryAsync(() => _service.MarkReviewedAsync(id.Value))) await LoadAsync();
    }
}
