using System.Data;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using Microsoft.Win32;
using Npgsql;
using MiniLabMonitoring.Models;
using MiniLabMonitoring.Views;

namespace MiniLabMonitoring.Helpers;

// [OOP: Structure] Shared screen helpers: message boxes and safe async calls that turn exceptions into friendly messages.
/// <summary>Message boxes, safe async calls and combo-box helpers shared by every view.</summary>
public static class UiHelper
{
    private const string AppTitle = "PLV-CEIT Lab Monitoring";

    public static void Info(string message) => MessageBox.Show(message, AppTitle, MessageBoxButton.OK, MessageBoxImage.Information);
    public static void Warn(string message) => MessageBox.Show(message, AppTitle, MessageBoxButton.OK, MessageBoxImage.Warning);
    public static void Error(string message) => MessageBox.Show(message, AppTitle, MessageBoxButton.OK, MessageBoxImage.Error);
    public static bool Confirm(string message) =>
        MessageBox.Show(message, "Please confirm", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

    /// <summary>Runs an action and shows a friendly message on failure. Returns true when it succeeded.</summary>
    public static async Task<bool> TryAsync(Func<Task> action)
    {
        try { await action(); return true; }
        catch (Exception ex) { HandleException(ex); return false; }
    }

    /// <summary>Runs a function and returns its result, or default when it failed (after showing a message).</summary>
    public static async Task<T?> TryGetAsync<T>(Func<Task<T>> func)
    {
        try { return await func(); }
        catch (Exception ex) { HandleException(ex); return default; }
    }

    private static void HandleException(Exception ex)
    {
        System.Diagnostics.Debug.WriteLine(ex);
        switch (ex)
        {
            case BusinessRuleException:
            case UnauthorizedAccessException:
                Warn(ex.Message);
                break;
            case PostgresException pg:
                Error(pg.SqlState == "23505"
                    ? "A record with the same unique value already exists."
                    : "The database rejected this operation. Please check the input and try again.");
                break;
            case NpgsqlException:
                Error("The database could not be reached. Check that PostgreSQL is running, then try again.");
                break;
            default:
                Error("Something went wrong while processing the request.");
                break;
        }
    }

    // ---- combo box helpers ----
    public static void FillLookup(ComboBox box, IEnumerable<LookupItem> items, string allText)
    {
        var list = new List<LookupItem> { new(0, allText) };
        list.AddRange(items);
        box.DisplayMemberPath = "Text";
        box.SelectedValuePath = "Id";
        box.ItemsSource = list;
        box.SelectedIndex = 0;
    }

    public static void FillStrings(ComboBox box, IEnumerable<string> items, string allText)
    {
        var list = new List<string> { allText };
        list.AddRange(items);
        box.ItemsSource = list;
        box.SelectedIndex = 0;
    }

    public static int? Selected(ComboBox box) => box.SelectedValue is int id && id != 0 ? id : null;
    public static string? SelectedText(ComboBox box) => box.SelectedIndex > 0 ? box.SelectedItem as string : null;
    public static string? Like(string? text) => string.IsNullOrWhiteSpace(text) ? null : $"%{text.Trim()}%";
    public static DateOnly? ToDate(DatePicker picker) => picker.SelectedDate is DateTime d ? DateOnly.FromDateTime(d) : null;

    /// <summary>Shows the columns of one DataRow as label/value pairs (used by the details windows).</summary>
    public static void FillDetails(Panel target, DataRow row, params string[] wideColumns)
    {
        target.Children.Clear();
        foreach (DataColumn col in row.Table.Columns)
        {
            if (col.ColumnName == "id") continue;
            string value = row.IsNull(col) ? "" : Convert.ToString(row[col]) ?? "";
            bool wide = wideColumns.Contains(col.ColumnName);
            var block = new StackPanel { Width = wide ? 560 : 270, Margin = new Thickness(0, 0, 28, 20) };
            block.Children.Add(new TextBlock { Text = col.ColumnName, FontSize = 13, Margin = new Thickness(0, 0, 0, 4), Foreground = (Brush)Application.Current.FindResource("MutedBrush") });
            block.Children.Add(new TextBlock { Text = value.Length == 0 ? "-" : value, FontSize = 15, TextWrapping = TextWrapping.Wrap, FontWeight = FontWeights.SemiBold });
            target.Children.Add(block);
        }
    }
}

// [OOP: Abstraction] Hides the DataGrid details (hide the id column, bind a table, read the selected row) from every view.
/// <summary>DataGrid helpers: hides the "id" column, binds a DataTable and tints rows.</summary>
public static class GridHelper
{
    // How the table width is shared. Weight = share of the free width (sentences get more); Min = narrowest allowed in pixels,
    // so a word such as "Maintenance" or an asset tag is never cut. Columns not listed get weight 1.2 and min 90.
    private static readonly Dictionary<string, (double Weight, double Min)> ColumnPlan = new()
    {
        ["Asset Tag"] = (1.2, 112), ["Record"] = (0.8, 84), ["Report"] = (0.8, 84), ["Priority"] = (0.9, 92), ["Status"] = (1.0, 112),
        ["Day"] = (1.0, 100), ["Start"] = (0.9, 92), ["End"] = (0.9, 92), ["Started"] = (1.0, 108), ["Completed"] = (1.0, 108),
        ["Submitted"] = (1.3, 118), ["Resolved"] = (1.3, 118), ["Last Updated"] = (1.3, 118), ["Cost"] = (0.9, 92),
        ["Condition"] = (1.0, 104), ["Availability"] = (1.2, 124), ["Type"] = (1.3, 124), ["Category"] = (1.2, 112),
        ["Section"] = (1.1, 104), ["Subject"] = (1.2, 108), ["Professor"] = (1.7, 120), ["Equipment"] = (1.7, 124),
        ["Assigned To"] = (1.4, 118), ["Reported By"] = (1.4, 118), ["Review"] = (1.2, 100), ["Brand"] = (1.0, 92),
        ["Model"] = (1.5, 124), ["Serial Number"] = (1.4, 120), ["Laboratory"] = (1.0, 100), ["Username"] = (1.3, 120),
        ["Name"] = (1.8, 130), ["Position"] = (1.5, 120), ["Role"] = (1.4, 120), ["Laboratories"] = (1.5, 120), ["Last Login"] = (1.2, 118),
        // sentences: wide and they wrap onto as many lines as needed
        ["Description"] = (2.6, 180), ["Issue"] = (2.4, 170), ["Remarks"] = (2.2, 170), ["Result"] = (2.2, 160),
        ["Status Remarks"] = (2.4, 170), ["Details"] = (2.6, 180), ["Specifications"] = (3.0, 200), ["Action Taken"] = (2.4, 170),
        ["Old Value"] = (1.5, 110), ["New Value"] = (1.5, 110), ["When"] = (1.3, 130), ["User"] = (1.1, 100), ["Action"] = (1.5, 130)
    };

    public static void Configure(DataGrid grid)
    {
        grid.AutoGeneratingColumn += (s, e) =>
        {
            if (e.PropertyName == "id") { e.Cancel = true; return; }

            // No horizontal scrolling: every column gets a share of the available width ("star" sizing) ...
            var (weight, min) = ColumnPlan.TryGetValue(e.PropertyName, out var plan) ? plan : (1.2, 90.0);
            e.Column.Width = new DataGridLength(weight, DataGridLengthUnitType.Star);
            e.Column.MinWidth = min;

            // ... and a value that does not fit on one line wraps onto the next, so the whole text is always readable.
            if (e.Column is DataGridTextColumn text)
            {
                var style = new Style(typeof(TextBlock));
                style.Setters.Add(new Setter(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center));
                style.Setters.Add(new Setter(TextBlock.TextWrappingProperty, TextWrapping.Wrap));
                text.ElementStyle = style;
            }
        };
    }

    /// <summary>Shows the table, and shows the "No records" message when it is empty (a TextBlock named txtEmpty beside the grid).</summary>
    // ---- the same four helpers for the per-laboratory tables (LabTables) ----
    public static void Configure(LabTables tables) { }                       // each tab's table configures itself
    public static void Bind(LabTables tables, DataTable table) => tables.Bind(table);
    public static int? SelectedId(LabTables tables) => tables.ActiveGrid == null ? null : SelectedId(tables.ActiveGrid);
    public static string? SelectedValue(LabTables tables, string column) => tables.ActiveGrid == null ? null : SelectedValue(tables.ActiveGrid, column);
    public static void TintRows(LabTables tables, string column, Func<string, Brush?> pick) => tables.AddInitializer(g => TintRows(g, column, pick));

    public static void Bind(DataGrid grid, DataTable table)
    {
        grid.ItemsSource = table.DefaultView;
        if (grid.Parent is Panel panel &&
            panel.Children.OfType<TextBlock>().FirstOrDefault(t => t.Name == "txtEmpty") is TextBlock empty)
            empty.Visibility = table.Rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    public static int? SelectedId(DataGrid grid) =>
        grid.SelectedItem is DataRowView row && row.Row.Table.Columns.Contains("id") ? Convert.ToInt32(row["id"]) : null;

    public static string? SelectedValue(DataGrid grid, string column) =>
        grid.SelectedItem is DataRowView row && row.Row.Table.Columns.Contains(column) ? Convert.ToString(row[column]) : null;

    /// <summary>
    /// Gives each row a background colour chosen from the text in one column. A selected row always shows the
    /// selection colour, so the user can still see which row is selected.
    /// </summary>
    public static void TintRows(DataGrid grid, string column, Func<string, Brush?> pick)
    {
        void Apply(DataGridRow row)
        {
            Brush? brush = null;
            if (row.IsSelected) brush = (Brush)Application.Current.FindResource("SelectedRowBrush");
            else if (row.Item is DataRowView rv && rv.Row.Table.Columns.Contains(column))
                brush = pick(Convert.ToString(rv[column]) ?? "");

            if (brush == null) row.ClearValue(Control.BackgroundProperty);
            else row.Background = brush;
        }

        grid.LoadingRow += (s, e) => Apply(e.Row);
        grid.SelectionChanged += (s, e) =>
        {
            foreach (object item in e.RemovedItems.Cast<object>().Concat(e.AddedItems.Cast<object>()))
                if (grid.ItemContainerGenerator.ContainerFromItem(item) is DataGridRow row) Apply(row);
        };
    }
}

public static class CsvExporter
{
    /// <summary>Asks where to save, then writes the table as a CSV file that opens in Excel.</summary>
    public static bool Save(DataTable table, string suggestedName)
    {
        var dialog = new SaveFileDialog { Filter = "CSV file (*.csv)|*.csv", FileName = suggestedName + ".csv" };
        if (dialog.ShowDialog() != true) return false;

        var columns = table.Columns.Cast<DataColumn>().Where(c => c.ColumnName != "id").ToList();
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(",", columns.Select(c => Escape(c.ColumnName))));
        foreach (DataRow row in table.Rows)
            sb.AppendLine(string.Join(",", columns.Select(c => Escape(row.IsNull(c) ? "" : Convert.ToString(row[c]) ?? ""))));
        File.WriteAllText(dialog.FileName, sb.ToString(), new UTF8Encoding(true));
        return true;
    }

    private static string Escape(string value) =>
        value.Contains('"') || value.Contains(',') || value.Contains('\n') ? "\"" + value.Replace("\"", "\"\"") + "\"" : value;
}
