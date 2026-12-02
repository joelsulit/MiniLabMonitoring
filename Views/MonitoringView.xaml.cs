using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using MiniLabMonitoring.Helpers;
using MiniLabMonitoring.Models;
using MiniLabMonitoring.Services;

namespace MiniLabMonitoring.Views;

// [OOP: Structure] UI ONLY: collects the new condition/availability and calls EquipmentService.UpdateStatusAsync.
public partial class MonitoringView : UserControl
{
    private readonly EquipmentService _service = new();
    private readonly LaboratoryService _labs = new();

    public MonitoringView()
    {
        InitializeComponent();
        GridHelper.Configure(grid);
        // kept out of the table so it fits next to the details panel; every one of them is shown in that panel
        grid.DetailOnlyColumns = new[] { "Category", "Brand", "Model", "Serial Number", "Specifications", "Acquired", "Cost" };
        GridHelper.TintRows(grid, "Condition", c => c is "Damaged" or "Poor" ? (Brush)FindResource("WarnRowBrush") : null);
        btnUpdate.Visibility = Session.CurrentUser!.HasPermission(Permission.UpdateEquipmentStatus) ? Visibility.Visible : Visibility.Collapsed;
        Loaded += async (s, e) => await InitAsync();
    }

    private async Task InitAsync()
    {
        await UiHelper.TryAsync(async () => UiHelper.FillLookup(cboLab, await _labs.GetLookupAsync(), "All laboratories"));
        UiHelper.FillStrings(cboCondition, EquipmentStatus.Conditions, "Any condition");
        UiHelper.FillStrings(cboAvailability, EquipmentStatus.Availabilities, "Any availability");
        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        var table = await UiHelper.TryGetAsync(() => _service.SearchAsync(txtSearch.Text, null, UiHelper.Selected(cboLab),
            UiHelper.SelectedText(cboCondition), UiHelper.SelectedText(cboAvailability)));
        if (table == null) return;
        GridHelper.Bind(grid, table);
        txtCount.Text = $"{table.Rows.Count} item(s)";
    }

    private async void Search_Click(object sender, RoutedEventArgs e) => await LoadAsync();

    private async void Clear_Click(object sender, RoutedEventArgs e)
    {
        txtSearch.Clear();
        cboLab.SelectedIndex = 0; cboCondition.SelectedIndex = 0; cboAvailability.SelectedIndex = 0;
        await LoadAsync();
    }

    private async void Update_Click(object sender, RoutedEventArgs e)
    {
        int? id = GridHelper.SelectedId(grid);
        if (id == null) { UiHelper.Info("Select an equipment first."); return; }
        string tag = GridHelper.SelectedValue(grid, "Asset Tag") ?? "";
        var fields = new[]
        {
            FieldSpec.Choice("cond", "Physical condition", EquipmentStatus.Conditions, GridHelper.SelectedValue(grid, "Condition"), true),
            FieldSpec.Choice("avail", "Availability", EquipmentStatus.Availabilities, GridHelper.SelectedValue(grid, "Availability"), true),
            FieldSpec.Multi("rem", "Status remarks")
        };
        if (FormDialog.Show(this, $"Update Status - {tag}", fields, async v =>
        {
            await _service.UpdateStatusAsync(id.Value, v.Str("cond")!, v.Str("avail")!, v.Str("rem"));
        }, "Save", "A new history entry is added with your name and the time. Earlier entries are never overwritten.")) await LoadAsync();
    }

    private void History_Click(object sender, RoutedEventArgs e)
    {
        int? id = GridHelper.SelectedId(grid);
        if (id == null) { UiHelper.Info("Select an equipment first."); return; }
        new EquipmentDetailsWindow(id.Value) { Owner = Window.GetWindow(this) }.ShowDialog();
    }
}
