using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using MiniLabMonitoring.Helpers;
using MiniLabMonitoring.Services;

namespace MiniLabMonitoring.Views;

// [OOP: Structure] UI ONLY: asks DashboardService for the numbers and tables and draws them.
public partial class DashboardView : UserControl
{
    private readonly DashboardService _service = new();

    public DashboardView()
    {
        InitializeComponent();
        Loaded += async (s, e) => await LoadAsync();
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e) => await LoadAsync();

    private async Task LoadAsync()
    {
        var user = Session.CurrentUser!;
        txtTitle.Text = user.DashboardHeading;
        txtSub.Text = $"Welcome, {user.FullName} ({user.DisplayPosition}).";
        cardsEquipment.Children.Clear();
        cardsWork.Children.Clear();
        sections.Children.Clear();

        var stats = await UiHelper.TryGetAsync(() => _service.GetStatsAsync());
        if (stats == null) return;

        // Cards are grouped by meaning, and coloured by what the number says (green = good, red = needs attention).
        AddCard(cardsEquipment, "Laboratories", stats.Laboratories, "AccentBlueBrush");
        AddCard(cardsEquipment, "Registered equipment", stats.Equipment, "AccentBlueBrush");
        AddCard(cardsEquipment, "Available", stats.Available, "AccentGreenBrush");
        AddCard(cardsEquipment, "In use", stats.InUse, "AccentGrayBrush");
        AddCard(cardsEquipment, "Under maintenance", stats.UnderMaintenance, "AccentAmberBrush");
        AddCard(cardsEquipment, "Damaged", stats.Damaged, "AccentRedBrush");
        AddCard(cardsWork, "Pending reports", stats.PendingReports, "AccentAmberBrush");
        AddCard(cardsWork, "Active maintenance", stats.ActiveMaintenance, "TealBrush");

        // [OOP: Polymorphism] GetDashboardSections() is overridden in every User subclass: same call, different dashboard per role.
        foreach (var section in user.GetDashboardSections())
        {
            var table = await UiHelper.TryGetAsync(() => _service.GetSectionAsync(section));
            if (table == null) continue;

            var content = new StackPanel();
            content.Children.Add(new TextBlock { Text = DashboardService.TitleOf(section), Style = (Style)FindResource("SectionTitle") });
            var grid = new DataGrid { MaxHeight = 360 };
            GridHelper.Configure(grid);
            GridHelper.Bind(grid, table);
            content.Children.Add(table.Rows.Count == 0
                ? new TextBlock { Text = "Nothing to show right now.", Style = (Style)FindResource("MutedText"), Margin = new Thickness(0, 4, 0, 4) }
                : grid);
            sections.Children.Add(new Border { Style = (Style)FindResource("Panel"), Margin = new Thickness(0, 0, 0, 30), Child = content });
        }
    }

    private void AddCard(Panel target, string label, int value, string accentKey)
    {
        var stack = new StackPanel();
        stack.Children.Add(new TextBlock { Text = value.ToString(), Style = (Style)FindResource("CardValue") });
        stack.Children.Add(new TextBlock { Text = label, Style = (Style)FindResource("CardLabel") });
        target.Children.Add(new Border { Style = (Style)FindResource("StatCard"), BorderBrush = (Brush)FindResource(accentKey), Child = stack });
    }
}
