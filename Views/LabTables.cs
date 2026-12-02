using System.Data;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using MiniLabMonitoring.Helpers;
using MiniLabMonitoring.Services;

namespace MiniLabMonitoring.Views;

// [OOP: Inheritance] LabTables inherits from WPF's UserControl, so it behaves like any other control and can be dropped into a page.
// [OOP: Encapsulation] The tabs, grids, filtering and the details panel are private. A page only calls Bind(table) and asks for the selected row.
// [OOP: Abstraction] One reusable component replaces six copies of "one big table": it splits any table by its Laboratory
// column into one tab (one table) per laboratory, hides the redundant Laboratory column, and slides in a details panel on the
// right when a row is selected, so the table stays visible on the left and never needs a horizontal scroll bar.
/// <summary>One table per laboratory (COMLAB 1 to 4) as tabs, with a details panel that slides in on the right.</summary>
public class LabTables : UserControl
{
    private sealed record LabPage(TabItem Tab, DataGrid Grid, TextBlock Empty);

    // the first of these columns that exists becomes the big title of the details panel
    private static readonly string[] TitleColumns = { "Asset Tag", "Report", "Record", "Username", "Name", "Section" };

    private readonly Grid _root = new();
    private readonly TabControl _tabs = new() { BorderThickness = new Thickness(0), Background = Brushes.White, Padding = new Thickness(0) };
    private readonly TextBlock _message = new();
    private readonly Dictionary<string, LabPage> _pages = new();
    private readonly List<Action<DataGrid>> _initializers = new();

    // details panel (right side)
    private readonly Border _detailHost = new() { Width = 0, ClipToBounds = true, BorderThickness = new Thickness(1, 0, 0, 0), Background = Brushes.White };
    private readonly Grid _detailInner = new();
    private readonly TextBlock _detailTitle = new();
    private readonly TextBlock _detailSub = new();
    private readonly StackPanel _detailBody = new();
    private bool _panelOpen;
    private object? _dismissedRow;          // the row whose panel the user closed with the X

    private DataTable? _table;
    private List<string>? _labNames;
    private bool _loadingNames;
    private string _builtKey = "";

    /// <summary>When false the whole table is shown as one (used for reports that already summarize every laboratory).</summary>
    public bool SplitByLab { get; set; } = true;
    public string LabColumn { get; set; } = "Laboratory";

    /// <summary>Columns left out of the table so it fits next to the panel; they are shown in the details panel instead.</summary>
    public IReadOnlyList<string> DetailOnlyColumns { get; set; } = Array.Empty<string>();

    private string _emptyMessage = "No records found. Try clearing the filters.";
    public string EmptyMessage
    {
        get => _emptyMessage;
        set { _emptyMessage = value; if (_table == null) _message.Text = value; }
    }

    public LabTables()
    {
        _message.Style = (Style)Application.Current.FindResource("EmptyState");
        _tabs.SelectionChanged += (s, e) => { if (ReferenceEquals(e.Source, _tabs)) UpdateDetails(); };   // ignore the grids' own events bubbling up

        // left: the tables (or a message); right: the details panel
        _root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _root.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var left = new Grid();
        left.Children.Add(_tabs);
        left.Children.Add(_message);
        _root.Children.Add(left);
        BuildDetailPanel();
        Grid.SetColumn(_detailHost, 1);
        _root.Children.Add(_detailHost);

        Content = _root;
        ShowMessage(EmptyMessage);
    }

    private void BuildDetailPanel()
    {
        var res = Application.Current;
        _detailHost.BorderBrush = (Brush)res.FindResource("LineBrush");
        _detailInner.Background = new SolidColorBrush(Color.FromRgb(0xFA, 0xFB, 0xFD));
        _detailInner.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });                       // header
        _detailInner.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });                       // title
        _detailInner.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1) });                     // divider
        _detailInner.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });  // fields

        // header: "DETAILS" caption + close button
        var close = new Button
        {
            Content = "\u2715", FontFamily = new FontFamily("Segoe UI Symbol"), FontSize = 14, Width = 38, Height = 38, MinHeight = 38,
            Padding = new Thickness(0), Margin = new Thickness(0), Style = (Style)res.FindResource("SecondaryButton"), ToolTip = "Close"
        };
        close.Click += (s, e) => { _dismissedRow = ActiveGrid?.SelectedItem; HidePanel(false); };
        var caption = new TextBlock { Text = "DETAILS", Style = (Style)res.FindResource("GroupHeading"), Margin = new Thickness(0), VerticalAlignment = VerticalAlignment.Center };
        var header = new DockPanel { Margin = new Thickness(28, 22, 20, 8) };
        DockPanel.SetDock(close, Dock.Right);
        header.Children.Add(close);
        header.Children.Add(caption);

        // title + subtitle
        _detailTitle.FontSize = 22;
        _detailTitle.FontWeight = FontWeights.SemiBold;
        _detailTitle.TextWrapping = TextWrapping.Wrap;
        _detailTitle.Foreground = (Brush)res.FindResource("NavyBrush");
        _detailSub.FontSize = 14;
        _detailSub.Foreground = (Brush)res.FindResource("MutedBrush");
        _detailSub.Margin = new Thickness(0, 4, 0, 0);
        var titleBox = new StackPanel { Margin = new Thickness(28, 0, 28, 20) };
        titleBox.Children.Add(_detailTitle);
        titleBox.Children.Add(_detailSub);

        var divider = new Border { Background = (Brush)res.FindResource("LineBrush") };
        var scroll = new ScrollViewer
        {
            Content = _detailBody, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
        };
        _detailBody.Margin = new Thickness(28, 22, 28, 28);

        Grid.SetRow(header, 0); Grid.SetRow(titleBox, 1); Grid.SetRow(divider, 2); Grid.SetRow(scroll, 3);
        _detailInner.Children.Add(header);
        _detailInner.Children.Add(titleBox);
        _detailInner.Children.Add(divider);
        _detailInner.Children.Add(scroll);
        _detailHost.Child = _detailInner;
    }

    /// <summary>The table of the tab that is open right now (null when there is none).</summary>
    public DataGrid? ActiveGrid =>
        _tabs.SelectedItem is TabItem tab && tab.Tag is string key && _pages.TryGetValue(key, out var page) ? page.Grid : null;

    /// <summary>Runs a set-up action (such as row tinting) on every table, now and for tables created later.</summary>
    public void AddInitializer(Action<DataGrid> init)
    {
        _initializers.Add(init);
        foreach (var page in _pages.Values) init(page.Grid);
    }

    public void Bind(DataTable table)
    {
        _table = table;
        if (SplitByLab && _labNames == null && !_loadingNames)
        {
            _loadingNames = true;
            _ = LoadNamesAsync();          // the laboratories this user may see, so a lab with no rows still gets its tab
        }
        Render();
    }

    private async Task LoadNamesAsync()
    {
        var items = await UiHelper.TryGetAsync(() => new LaboratoryService().GetLookupAsync());
        _loadingNames = false;
        if (items == null) return;
        _labNames = items.Select(i => i.Text).ToList();
        Render();
    }

    private void Render()
    {
        if (_table == null) { ShowMessage(EmptyMessage); return; }

        var names = new List<string>();
        bool split = SplitByLab && _table.Columns.Contains(LabColumn);
        if (split)
        {
            names.AddRange(_labNames ?? new List<string>());
            foreach (DataRow row in _table.Rows)
            {
                string name = Convert.ToString(row[LabColumn]) ?? "";
                if (name.Length > 0 && !names.Contains(name)) names.Add(name);
            }
        }
        else names.Add("Results");

        if (names.Count == 0) { ShowMessage(EmptyMessage); return; }

        // a different set of hidden columns (a different report) needs fresh tables
        string key = string.Join("|", DetailOnlyColumns);
        if (key != _builtKey)
        {
            _builtKey = key;
            _pages.Clear();
            _tabs.Items.Clear();
        }

        string? previous = (_tabs.SelectedItem as TabItem)?.Tag as string;
        if (!_pages.Keys.SequenceEqual(names))
        {
            _pages.Clear();
            _tabs.Items.Clear();
            foreach (string name in names) CreatePage(name, split);
        }

        var counts = new Dictionary<string, int>();
        foreach (string name in names) counts[name] = UpdatePage(name, split);

        // keep the tab the user was on; if it has nothing, jump to the first tab that has records
        string pick = previous != null && names.Contains(previous) ? previous : names[0];
        if (counts[pick] == 0 && counts.Values.Any(c => c > 0)) pick = names.First(n => counts[n] > 0);
        _tabs.SelectedItem = _pages[pick].Tab;

        _message.Visibility = Visibility.Collapsed;
        _tabs.Visibility = Visibility.Visible;
        UpdateDetails();
    }

    private void CreatePage(string name, bool split)
    {
        var grid = new DataGrid();
        GridHelper.Configure(grid);
        grid.AutoGeneratingColumn += (s, e) =>
        {
            if (split && e.PropertyName == LabColumn) e.Cancel = true;              // the tab already says which lab
            if (DetailOnlyColumns.Contains(e.PropertyName)) e.Cancel = true;        // shown in the details panel instead
        };
        grid.SelectionChanged += (s, e) => { if (ReferenceEquals(grid, ActiveGrid)) UpdateDetails(); };
        foreach (var init in _initializers) init(grid);

        var empty = new TextBlock { Style = (Style)FindResource("EmptyState"), Visibility = Visibility.Collapsed };
        var content = new Grid();
        content.Children.Add(grid);
        content.Children.Add(empty);

        var tab = new TabItem { Header = name, Content = content, Tag = name };
        _tabs.Items.Add(tab);
        _pages[name] = new LabPage(tab, grid, empty);
    }

    private int UpdatePage(string name, bool split)
    {
        var page = _pages[name];
        var view = new DataView(_table!);
        if (split) view.RowFilter = $"[{LabColumn}] = '{name.Replace("'", "''")}'";
        page.Grid.ItemsSource = view;
        page.Empty.Text = split ? $"Nothing for {name} with the current filters." : EmptyMessage;
        page.Empty.Visibility = view.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        page.Tab.Header = $"{name}    {view.Count}";
        return view.Count;
    }

    // ---------------- details panel ----------------

    /// <summary>Opens (or updates) the panel for the selected row, or slides it away when nothing is selected.</summary>
    private void UpdateDetails()
    {
        if (ActiveGrid?.SelectedItem is DataRowView selected)
        {
            if (ReferenceEquals(selected, _dismissedRow)) return;      // the user closed the panel for this row
            _dismissedRow = null;
            FillPanel(selected.Row);
            ShowPanel();
        }
        else
        {
            _dismissedRow = null;
            HidePanel(false);
        }
    }

    private void FillPanel(DataRow row)
    {
        var res = Application.Current;
        bool labInSubtitle = SplitByLab && row.Table.Columns.Contains(LabColumn);

        string? title = null;
        foreach (string column in TitleColumns)
            if (row.Table.Columns.Contains(column) && !row.IsNull(column)) { title = Convert.ToString(row[column]); break; }
        title ??= row.Table.Columns.Cast<DataColumn>().Where(c => c.ColumnName != "id").Select(c => Convert.ToString(row[c])).FirstOrDefault();
        _detailTitle.Text = string.IsNullOrWhiteSpace(title) ? "Record" : title;
        _detailSub.Text = labInSubtitle ? Convert.ToString(row[LabColumn]) ?? "" : "";
        _detailSub.Visibility = labInSubtitle ? Visibility.Visible : Visibility.Collapsed;

        _detailBody.Children.Clear();
        foreach (DataColumn col in row.Table.Columns)
        {
            if (col.ColumnName == "id" || (labInSubtitle && col.ColumnName == LabColumn)) continue;
            string value = row.IsNull(col) ? "" : Convert.ToString(row[col]) ?? "";

            var field = new StackPanel { Margin = new Thickness(0, 0, 0, 20) };
            field.Children.Add(new TextBlock
            {
                Text = col.ColumnName.ToUpperInvariant(), FontSize = 12, FontWeight = FontWeights.SemiBold,
                Foreground = (Brush)res.FindResource("MutedBrush"), Margin = new Thickness(0, 0, 0, 4)
            });
            field.Children.Add(new TextBlock
            {
                Text = value.Length == 0 ? "-" : value, FontSize = 15, TextWrapping = TextWrapping.Wrap,
                Foreground = (Brush)res.FindResource("TextBrush")
            });
            _detailBody.Children.Add(field);
        }
    }

    private double PanelWidth => (Window.GetWindow(this)?.ActualWidth ?? 1600) < 1500 ? 330 : 380;

    private void ShowPanel()
    {
        double width = PanelWidth;
        _detailInner.Width = width;                       // fixed inner width, so the content does not re-flow while sliding
        if (_panelOpen && _detailHost.Width == width) return;
        _panelOpen = true;
        Animate(width);
    }

    private void HidePanel(bool instant)
    {
        _panelOpen = false;
        if (instant) { _detailHost.BeginAnimation(WidthProperty, null); _detailHost.Width = 0; }
        else Animate(0);
    }

    private void Animate(double to) =>
        _detailHost.BeginAnimation(WidthProperty, new DoubleAnimation(to, TimeSpan.FromMilliseconds(220))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        });

    private void ShowMessage(string text)
    {
        _message.Text = text;
        _message.Visibility = Visibility.Visible;
        _tabs.Visibility = Visibility.Collapsed;
        HidePanel(true);
    }
}
