using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using MiniLabMonitoring.Helpers;
using MiniLabMonitoring.Models;
using MiniLabMonitoring.Services;

namespace MiniLabMonitoring.Views;

// [OOP: Structure] UI ONLY: each click handler collects input, builds a Laboratory object, and calls LaboratoryService.
public partial class LaboratoryView : UserControl
{
    private readonly LaboratoryService _service = new();
    private readonly EquipmentService _equipment = new();

    public LaboratoryView()
    {
        InitializeComponent();
        GridHelper.Configure(grid);
        bool manage = Session.CurrentUser!.HasPermission(Permission.ManageLaboratories);
        btnAdd.Visibility = btnEdit.Visibility = btnAssign.Visibility = manage ? Visibility.Visible : Visibility.Collapsed;
        Loaded += async (s, e) => await LoadAsync();
    }

    private async Task LoadAsync()
    {
        var table = await UiHelper.TryGetAsync(() => _service.GetLaboratoriesAsync());
        if (table != null) GridHelper.Bind(grid, table);
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e) => await LoadAsync();

    private async void Add_Click(object sender, RoutedEventArgs e)
    {
        if (FormDialog.Show(this, "Add Laboratory", LabFields(null), async v =>
        {
            await _service.AddAsync(ToLab(v, 0));
        })) await LoadAsync();
    }

    private async void Edit_Click(object sender, RoutedEventArgs e)
    {
        int? id = GridHelper.SelectedId(grid);
        if (id == null) { UiHelper.Info("Select a laboratory first."); return; }
        var lab = await UiHelper.TryGetAsync(() => _service.GetAsync(id.Value));
        if (lab == null) return;
        if (FormDialog.Show(this, "Edit Laboratory", LabFields(lab), async v =>
        {
            await _service.UpdateAsync(ToLab(v, lab.LaboratoryId));
        })) await LoadAsync();
    }

    private void Details_Click(object sender, RoutedEventArgs e) => OpenDetails();
    private void Grid_DoubleClick(object sender, MouseButtonEventArgs e) => OpenDetails();

    private void OpenDetails()
    {
        int? id = GridHelper.SelectedId(grid);
        if (id == null) { UiHelper.Info("Select a laboratory first."); return; }
        new LaboratoryDetailsWindow(id.Value, GridHelper.SelectedValue(grid, "Laboratory") ?? "Laboratory") { Owner = Window.GetWindow(this) }.ShowDialog();
    }

    private async void Assign_Click(object sender, RoutedEventArgs e)
    {
        int? labId = GridHelper.SelectedId(grid);
        if (labId == null) { UiHelper.Info("Select the laboratory that should receive the equipment."); return; }
        var items = await UiHelper.TryGetAsync(() => _equipment.GetEquipmentLookupAsync(labId));   // equipment NOT already in this laboratory
        if (items == null) return;
        if (items.Count == 0) { UiHelper.Info("There is no equipment in other laboratories to assign."); return; }

        string labName = GridHelper.SelectedValue(grid, "Laboratory") ?? "";
        if (FormDialog.Show(this, $"Assign Equipment to {labName}", new[] { FieldSpec.Combo("eq", "Equipment", items, null, true) }, async v =>
        {
            await _service.AssignEquipmentAsync(v.Int("eq")!.Value, labId.Value);
        }, "Assign", "The equipment is moved to this laboratory. Its history is kept.")) await LoadAsync();
    }

    private static IEnumerable<FieldSpec> LabFields(Laboratory? lab) => new[]
    {
        FieldSpec.Text("name", "Laboratory name", lab?.LaboratoryName, true),
        FieldSpec.Text("loc", "Location", lab?.Location ?? "PLV-CEIT Building", true),
        FieldSpec.Multi("desc", "Description", lab?.Description),
        FieldSpec.Check("active", "Active", lab?.IsActive ?? true)
    };

    private static Laboratory ToLab(Dictionary<string, object?> v, int id) => new()
    {
        LaboratoryId = id,
        LaboratoryName = v.Str("name") ?? "",
        Location = v.Str("loc") ?? "",
        Description = v.Str("desc"),
        IsActive = v.Bool("active")
    };
}
