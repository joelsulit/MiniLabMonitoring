using System.Windows;
using System.Windows.Controls;
using MiniLabMonitoring.Helpers;
using MiniLabMonitoring.Services;

namespace MiniLabMonitoring.Views;

// [OOP: Structure] UI ONLY: filters and shows the log returned by ActivityLogService.
/// <summary>Shows the newest 500 matching log entries. Pass a user id to see one person's activity.</summary>
public partial class ActivityLogView : UserControl
{
    private readonly ActivityLogService _service = new();
    private readonly int? _userId;

    public ActivityLogView(int? userId)
    {
        InitializeComponent();
        _userId = userId;
        if (userId != null) txtTitle.Text = "User Activity";
        GridHelper.Configure(grid);
        Loaded += async (s, e) => await LoadAsync();
    }

    private async Task LoadAsync()
    {
        var table = await UiHelper.TryGetAsync(() => _service.SearchAsync(txtSearch.Text, UiHelper.ToDate(dpFrom), UiHelper.ToDate(dpTo), _userId));
        if (table == null) return;
        GridHelper.Bind(grid, table);
        txtCount.Text = $"{table.Rows.Count} entr(ies), newest first";
    }

    private async void Search_Click(object sender, RoutedEventArgs e) => await LoadAsync();

    private async void Clear_Click(object sender, RoutedEventArgs e)
    {
        txtSearch.Clear(); dpFrom.SelectedDate = null; dpTo.SelectedDate = null;
        await LoadAsync();
    }
}
