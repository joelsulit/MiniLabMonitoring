using System.Windows;
using System.Windows.Controls;
using MiniLabMonitoring.Helpers;
using MiniLabMonitoring.Models;
using MiniLabMonitoring.Services;

namespace MiniLabMonitoring.Views;

// [OOP: Structure] UI ONLY: builds an Equipment object from the form and calls EquipmentService. No SQL, no rules.
public partial class EquipmentView : UserControl
{
    private readonly EquipmentService _service = new();
    private readonly LaboratoryService _labs = new();

    public EquipmentView()
    {
        InitializeComponent();
        GridHelper.Configure(grid);
        // kept out of the table so it fits next to the details panel; every one of them is shown in that panel
        grid.DetailOnlyColumns = new[] { "Brand", "Model", "Serial Number", "Specifications", "Status Remarks", "Acquired", "Cost" };
        bool manage = Session.CurrentUser!.HasPermission(Permission.ManageEquipment);
        btnAdd.Visibility = btnEdit.Visibility = btnDelete.Visibility = btnCategory.Visibility = manage ? Visibility.Visible : Visibility.Collapsed;
        Loaded += async (s, e) => await InitAsync();
    }

    private async Task InitAsync()
    {
        await UiHelper.TryAsync(async () =>
        {
            UiHelper.FillLookup(cboCategory, await _service.GetCategoriesAsync(), "All categories");
            UiHelper.FillLookup(cboLab, await _labs.GetLookupAsync(), "All laboratories");
        });
        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        var table = await UiHelper.TryGetAsync(() => _service.SearchAsync(txtSearch.Text, UiHelper.Selected(cboCategory), UiHelper.Selected(cboLab)));
        if (table == null) return;
        GridHelper.Bind(grid, table);
        txtCount.Text = $"{table.Rows.Count} item(s)";
    }

    private async void Search_Click(object sender, RoutedEventArgs e) => await LoadAsync();

    private async void Clear_Click(object sender, RoutedEventArgs e)
    {
        txtSearch.Clear();
        cboCategory.SelectedIndex = 0;
        cboLab.SelectedIndex = 0;
        await LoadAsync();
    }

    private async Task<(List<LookupItem> Categories, List<LookupItem> Labs)?> LoadListsAsync()
    {
        var result = await UiHelper.TryGetAsync(async () =>
        {
            var cats = await _service.GetCategoriesAsync();
            var labs = await _labs.GetAllLookupAsync();
            return (Categories: cats, Labs: labs);
        });
        return result.Categories == null ? null : result;
    }

    private static List<FieldSpec> EquipmentFields(Equipment? e, List<LookupItem> cats, List<LookupItem> labs, int? defaultLab)
    {
        var list = new List<FieldSpec>
        {
            FieldSpec.Heading("Identification"),
            FieldSpec.Text("tag", "Asset tag", e?.AssetTag, true),
            FieldSpec.Text("name", "Equipment name", e?.EquipmentName, true),
            FieldSpec.Combo("cat", "Category", cats, e?.CategoryId, true),
            FieldSpec.Text("brand", "Brand", e?.Brand),
            FieldSpec.Text("model", "Model", e?.Model),
            FieldSpec.Text("serial", "Serial number", e?.SerialNumber),
            FieldSpec.Heading("Specifications"),
            FieldSpec.Multi("specs", "CPU, RAM, operating system, BIOS, power supply, peripherals", e?.Specifications),
            FieldSpec.Heading("Assignment and purchase"),
            FieldSpec.Combo("lab", "Assigned laboratory", labs, e?.LaboratoryId ?? defaultLab, true),
            FieldSpec.Date("acq", "Acquisition date", e?.AcquisitionDate),
            FieldSpec.Text("cost", "Purchase cost (PHP)", e?.PurchaseCost?.ToString("0.00")),
            FieldSpec.Heading("Notes"),
            FieldSpec.Multi("rem", "Remarks", e?.Remarks)
        };
        if (e == null)
        {
            list.Add(FieldSpec.Heading("Initial status"));
            list.Add(FieldSpec.Choice("cond", "Initial physical condition", EquipmentStatus.Conditions, "Good", true));
            list.Add(FieldSpec.Choice("avail", "Initial availability", EquipmentStatus.Availabilities, "Available", true));
        }
        return list;
    }

    private static Equipment ToEquipment(Dictionary<string, object?> v, int id) => new()
    {
        EquipmentId = id,
        AssetTag = v.Str("tag") ?? "",
        EquipmentName = v.Str("name") ?? "",
        CategoryId = v.Int("cat") ?? 0,
        Brand = ValidationHelper.Optional(v.Str("brand"), "Brand", 80),
        Model = ValidationHelper.Optional(v.Str("model"), "Model", 80),
        SerialNumber = ValidationHelper.Optional(v.Str("serial"), "Serial number", 80),
        Specifications = ValidationHelper.Optional(v.Str("specs"), "Specifications", 600),
        LaboratoryId = v.Int("lab") ?? 0,
        AcquisitionDate = v.Date("acq"),
        PurchaseCost = ValidationHelper.ParseMoney(v.Str("cost"), "Purchase cost"),
        Remarks = ValidationHelper.Optional(v.Str("rem"), "Remarks", 500)
    };

    private async void Add_Click(object sender, RoutedEventArgs e)
    {
        var lists = await LoadListsAsync();
        if (lists == null) return;
        var fields = EquipmentFields(null, lists.Value.Categories, lists.Value.Labs, UiHelper.Selected(cboLab));
        // [OOP: Structure] Thin click handler: collect input -> build an Equipment object -> call the service. No SQL and no rules here.
        if (FormDialog.Show(this, "Register Equipment", fields, async v =>
        {
            await _service.AddAsync(ToEquipment(v, 0), v.Str("cond")!, v.Str("avail")!, null);
        })) await LoadAsync();
    }

    private async void Edit_Click(object sender, RoutedEventArgs e)
    {
        int? id = GridHelper.SelectedId(grid);
        if (id == null) { UiHelper.Info("Select an equipment first."); return; }
        var current = await UiHelper.TryGetAsync(() => _service.GetAsync(id.Value));
        var lists = current == null ? null : await LoadListsAsync();
        if (current == null || lists == null) return;
        if (FormDialog.Show(this, "Edit Equipment", EquipmentFields(current, lists.Value.Categories, lists.Value.Labs, null), async v =>
        {
            await _service.UpdateAsync(ToEquipment(v, id.Value));
        })) await LoadAsync();
    }

    private async void Delete_Click(object sender, RoutedEventArgs e)
    {
        int? id = GridHelper.SelectedId(grid);
        if (id == null) { UiHelper.Info("Select an equipment first."); return; }
        string tag = GridHelper.SelectedValue(grid, "Asset Tag") ?? "";
        if (!UiHelper.Confirm($"Delete equipment {tag}?\n\nThis cannot be undone. Equipment that has reports or maintenance records cannot be deleted.")) return;
        if (await UiHelper.TryAsync(() => _service.DeleteAsync(id.Value))) await LoadAsync();
    }

    private void Details_Click(object sender, RoutedEventArgs e)
    {
        int? id = GridHelper.SelectedId(grid);
        if (id == null) { UiHelper.Info("Select an equipment first."); return; }
        new EquipmentDetailsWindow(id.Value) { Owner = Window.GetWindow(this) }.ShowDialog();
    }

    private async void Category_Click(object sender, RoutedEventArgs e)
    {
        if (FormDialog.Show(this, "Add Equipment Category", new[]
        {
            FieldSpec.Text("name", "Category name", null, true),
            FieldSpec.Text("desc", "Description")
        }, async v => { await _service.AddCategoryAsync(v.Str("name") ?? "", v.Str("desc")); }))
        {
            await UiHelper.TryAsync(async () => UiHelper.FillLookup(cboCategory, await _service.GetCategoriesAsync(), "All categories"));
        }
    }
}
