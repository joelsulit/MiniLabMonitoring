using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using MiniLabMonitoring.Helpers;
using MiniLabMonitoring.Repositories;
using MiniLabMonitoring.Services;

namespace MiniLabMonitoring.Views;

// [OOP: Structure] The shell: builds the sidebar from what the signed-in User object may do, and opens the right view. No business rules.
public partial class MainWindow : Window
{
    private readonly AuthenticationService _auth = new();
    private bool _returnToLogin;
    private bool _loggedOutLogged;
    private Button? _activeButton;

    public MainWindow()
    {
        InitializeComponent();
        var user = Session.CurrentUser!;
        txtUser.Text = user.FullName;
        txtRole.Text = user.DisplayPosition;
        BuildNavigation();
        Loaded += (s, e) => Navigate("dashboard");
        // on small screens (for example 1366 px wide) the sidebar is narrower so the tables get more room
        SizeChanged += (s, e) => colSidebar.Width = new GridLength(ActualWidth < 1500 ? 235 : 270);
        Closing += OnClosing;
        Closed += (s, e) =>
        {
            Session.SignOut();
            if (_returnToLogin) new LoginWindow().Show();
            else Application.Current.Shutdown();
        };
    }

    // Only the menu items the signed-in role is allowed to use are created.
    private void BuildNavigation()
    {
        string? lastGroup = null;
        // [OOP: Polymorphism] GetNavigation calls user.HasPermission(...) on the signed-in User. An Admin, a VitsOfficer and a Viewer
        // run DIFFERENT overridden versions of that method, so the same code builds a different menu for each role.
        foreach (var item in PermissionHelper.GetNavigation(Session.CurrentUser!))
        {
            if (item.Group != "" && item.Group != lastGroup)
            {
                navPanel.Children.Add(new TextBlock
                {
                    Text = item.Group, FontSize = 12, FontWeight = FontWeights.Bold,
                    Foreground = (Brush)FindResource("TealLightBrush"), Margin = new Thickness(30, 26, 0, 8)
                });
                lastGroup = item.Group;
            }
            var button = new Button { Content = item.Title, Tag = item.Key, Style = (Style)FindResource("NavButton") };
            button.Click += (s, e) => Navigate(item.Key, button);
            navPanel.Children.Add(button);
        }
    }

    private void Navigate(string key, Button? source = null)
    {
        var user = Session.CurrentUser!;
        if (!PermissionHelper.CanNavigate(user, key))
        {
            UiHelper.Warn("Your role is not allowed to open this page.");
            return;
        }

        UserControl view = key switch
        {
            "dashboard" => new DashboardView(),
            "labs" => new LaboratoryView(),
            "schedule" => new LaboratoryScheduleView(),
            "equipment" => new EquipmentView(),
            "monitoring" => new MonitoringView(),
            "reports" => new TechnicalReportView(),
            "maintenance" => new MaintenanceView(false),
            "history" => new MaintenanceView(true),
            "rep_equipment" => new ReportsView(ReportGroup.Equipment),
            "rep_maintenance" => new ReportsView(ReportGroup.Maintenance),
            "rep_schedule" => new ReportsView(ReportGroup.Schedule),
            "users" => new UserManagementView(),
            "logs" => new ActivityLogView(null),
            _ => new DashboardView()
        };
        content.Content = view;

        // highlight the open page: lighter background plus a teal strip on the left
        if (_activeButton != null)
        {
            _activeButton.Background = Brushes.Transparent;
            _activeButton.BorderBrush = Brushes.Transparent;
        }
        _activeButton = source ?? navPanel.Children.OfType<Button>().FirstOrDefault(b => (string?)b.Tag == key);
        if (_activeButton != null)
        {
            _activeButton.Background = (Brush)FindResource("NavyLightBrush");
            _activeButton.BorderBrush = (Brush)FindResource("TealBrush");
        }
    }

    private void Logout_Click(object sender, RoutedEventArgs e)
    {
        _returnToLogin = true;
        Close();
    }

    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (_loggedOutLogged) return;
        _loggedOutLogged = true;
        try { Task.Run(() => _auth.LogoutAsync()).GetAwaiter().GetResult(); }   // runs off the UI thread, so it cannot deadlock
        catch (Exception) { /* closing must never fail because the log could not be written */ }
    }
}
