using System.Windows;
using System.Windows.Controls;
using MiniLabMonitoring.Helpers;
using MiniLabMonitoring.Models;
using MiniLabMonitoring.Services;

namespace MiniLabMonitoring.Views;

// [OOP: Structure] UI ONLY: forms for accounts; the rules (last administrator, no self-deactivation) are in UserService.
public partial class UserManagementView : UserControl
{
    private readonly UserService _service = new();
    private readonly LaboratoryService _labs = new();
    private List<LookupItem> _roles = new();

    // Suggestions only: the field is editable, so any official position can be typed.
    private static readonly string[] Positions =
    {
        "VITS President", "VITS Vice President", "VITS Secretary", "VITS Treasurer", "VITS Officer", "Section Technical Officer"
    };

    public UserManagementView()
    {
        InitializeComponent();
        GridHelper.Configure(grid);
        Loaded += async (s, e) => await InitAsync();
    }

    private async Task InitAsync()
    {
        var roles = await UiHelper.TryGetAsync(() => _service.GetRolesAsync());
        if (roles != null)
        {
            _roles = roles;
            UiHelper.FillLookup(cboRole, roles, "All roles");
        }
        UiHelper.FillStrings(cboStatus, new[] { "Active", "Inactive", "Pending" }, "Any status");
        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        var table = await UiHelper.TryGetAsync(() => _service.SearchAsync(UiHelper.Like(txtSearch.Text), UiHelper.Selected(cboRole), UiHelper.SelectedText(cboStatus)));
        if (table == null) return;
        GridHelper.Bind(grid, table);
        txtCount.Text = $"{table.Rows.Count} account(s)";
    }

    private async void Search_Click(object sender, RoutedEventArgs e) => await LoadAsync();

    private async void Clear_Click(object sender, RoutedEventArgs e)
    {
        txtSearch.Clear(); cboRole.SelectedIndex = 0; cboStatus.SelectedIndex = 0;
        await LoadAsync();
    }

    private static UserInput ToInput(Dictionary<string, object?> v, string username) => new(
        username, v.Str("first") ?? "", v.Str("mi"), v.Str("last") ?? "", v.Str("suffix"), v.Str("pos"), v.Int("role"), v.Bool("active"));

    private async void Create_Click(object sender, RoutedEventArgs e)
    {
        string? temporary = null;
        var fields = new[]
        {
            FieldSpec.Heading("Person"),
            FieldSpec.Text("first", "First name", null, true),
            FieldSpec.Text("mi", "Middle initial"),
            FieldSpec.Text("last", "Last name", null, true),
            FieldSpec.Text("suffix", "Suffix (Jr., III...)"),
            FieldSpec.Editable("pos", "Official position (pick one or type)", Positions),
            FieldSpec.Heading("Account"),
            FieldSpec.Text("username", "Username (lowercase, e.g. juan.delacruz)", null, true),
            FieldSpec.Combo("role", "Role", _roles, null, false, true),
            FieldSpec.Check("active", "Active (needs a role)", false)
        };
        if (FormDialog.Show(this, "Create Account", fields, async v =>
        {
            temporary = await _service.CreateAsync(ToInput(v, v.Str("username") ?? ""));
        }, "Create", "A one-time password is generated. The person must change it at first sign-in."))
        {
            UiHelper.Info($"Account created.\n\nOne-time password (shown only now):\n\n{temporary}");
            await LoadAsync();
        }
        await Task.CompletedTask;
    }

    private async void Edit_Click(object sender, RoutedEventArgs e)
    {
        int? id = GridHelper.SelectedId(grid);
        if (id == null) { UiHelper.Info("Select an account first."); return; }
        var rec = await UiHelper.TryGetAsync(() => _service.GetAsync(id.Value));
        if (rec == null) return;
        int? roleId = _roles.FirstOrDefault(r => r.Text == rec.RoleName)?.Id;
        var fields = new[]
        {
            FieldSpec.Heading("Person"),
            FieldSpec.Text("first", "First name", rec.FirstName, true),
            FieldSpec.Text("mi", "Middle initial", rec.MiddleInitial),
            FieldSpec.Text("last", "Last name", rec.LastName, true),
            FieldSpec.Text("suffix", "Suffix", rec.Suffix),
            FieldSpec.Editable("pos", "Official position (pick one or type)", Positions, rec.PositionTitle),
            FieldSpec.Heading("Access"),
            FieldSpec.Combo("role", "Role", _roles, roleId, false, true),
            FieldSpec.Check("active", "Active (needs a role)", rec.IsActive)
        };
        if (FormDialog.Show(this, $"Edit {rec.Username}", fields, async v =>
        {
            await _service.UpdateAsync(id.Value, ToInput(v, rec.Username));
        })) await LoadAsync();
    }

    private async void Toggle_Click(object sender, RoutedEventArgs e)
    {
        int? id = GridHelper.SelectedId(grid);
        if (id == null) { UiHelper.Info("Select an account first."); return; }
        string status = GridHelper.SelectedValue(grid, "Status") ?? "";
        string user = GridHelper.SelectedValue(grid, "Username") ?? "";
        string verb = status == "Active" ? "Deactivate" : "Activate";
        if (!UiHelper.Confirm($"{verb} the account \"{user}\"?")) return;
        if (await UiHelper.TryAsync(() => _service.ToggleActiveAsync(id.Value))) await LoadAsync();
    }

    private async void Reset_Click(object sender, RoutedEventArgs e)
    {
        int? id = GridHelper.SelectedId(grid);
        if (id == null) { UiHelper.Info("Select an account first."); return; }
        string user = GridHelper.SelectedValue(grid, "Username") ?? "";
        if (!UiHelper.Confirm($"Reset the password of \"{user}\"? The old password stops working immediately.")) return;
        string? temp = await UiHelper.TryGetAsync(() => _service.ResetPasswordAsync(id.Value));
        if (temp != null) UiHelper.Info($"One-time password for {user} (shown only now):\n\n{temp}\n\nThey must change it at the next sign-in.");
    }

    private async void Labs_Click(object sender, RoutedEventArgs e)
    {
        int? id = GridHelper.SelectedId(grid);
        if (id == null) { UiHelper.Info("Select an account first."); return; }
        string user = GridHelper.SelectedValue(grid, "Username") ?? "";
        if (GridHelper.SelectedValue(grid, "Role") == RoleNames.Admin) { UiHelper.Info("Administrators can access every laboratory."); return; }

        var data = await UiHelper.TryGetAsync(async () => (Labs: await _labs.GetAllLookupAsync(), Assigned: await _service.GetLabAccessAsync(id.Value)));
        if (data.Labs == null) return;
        var fields = data.Labs.Select(l => FieldSpec.Check($"lab{l.Id}", l.Text, data.Assigned.Contains(l.Id))).ToList();
        FormDialog.Show(this, $"Laboratory access - {user}", fields, async v =>
        {
            var ids = data.Labs.Where(l => v.Bool($"lab{l.Id}")).Select(l => l.Id).ToArray();
            await _service.SetLabAccessAsync(id.Value, ids);
        }, "Save", "VITS officers, technical officers and viewers can only see the laboratories ticked here.");
        await LoadAsync();
    }

    private void Activity_Click(object sender, RoutedEventArgs e)
    {
        int? id = GridHelper.SelectedId(grid);
        if (id == null) { UiHelper.Info("Select an account first."); return; }
        var window = new Window
        {
            Title = $"Activity - {GridHelper.SelectedValue(grid, "Username")}", Width = 1000, Height = 600,
            Owner = Window.GetWindow(this), WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new ActivityLogView(id)
        };
        window.ShowDialog();
    }
}
