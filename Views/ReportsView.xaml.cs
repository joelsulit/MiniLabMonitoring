using System.Data;
using System.Windows;
using System.Windows.Controls;
using MiniLabMonitoring.Helpers;
using MiniLabMonitoring.Repositories;
using MiniLabMonitoring.Services;

namespace MiniLabMonitoring.Views;

public enum ReportGroup { Equipment, Maintenance, Schedule }

public record ReportOption(ReportType Type, string Title)
{
    public override string ToString() => Title;
}

// [OOP: Structure] UI ONLY: picks a report type and filters, calls ReportGeneratorService, shows and exports the result.
public partial class ReportsView : UserControl
{
    private readonly ReportGeneratorService _service = new();
    private readonly LaboratoryService _labs = new();
    private readonly ReportGroup _group;
    private DataTable? _current;
    private string _currentTitle = "report";

    public ReportsView(ReportGroup group)
    {
        InitializeComponent();
        _group = group;
        GridHelper.Configure(grid);
        txtTitle.Text = group switch { ReportGroup.Equipment => "Equipment Reports", ReportGroup.Maintenance => "Maintenance Reports", _ => "Schedule Reports" };
        Loaded += async (s, e) => await InitAsync();
    }

    private async Task InitAsync()
    {
        cboReport.ItemsSource = _group switch
        {
            ReportGroup.Equipment => new List<ReportOption>
            {
                new(ReportType.EquipmentInventory, "Equipment Inventory Report"),
                new(ReportType.LaboratorySummary, "Laboratory Equipment Summary"),
                new(ReportType.EquipmentCondition, "Equipment Condition Report"),
                new(ReportType.EquipmentAvailability, "Equipment Availability Report")
            },
            ReportGroup.Maintenance => new List<ReportOption>
            {
                new(ReportType.TechnicalIssues, "Technical Issue Report"),
                new(ReportType.MaintenanceHistory, "Maintenance History Report")
            },
            _ => new List<ReportOption> { new(ReportType.LaboratorySchedule, "Laboratory Schedule Report") }
        };
        await UiHelper.TryAsync(async () => UiHelper.FillLookup(cboLab, await _labs.GetLookupAsync(), "All laboratories"));
        cboReport.SelectedIndex = 0;
    }

    private void Report_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (cboReport.SelectedItem is not ReportOption option) return;
        var statuses = ReportGeneratorService.GetStatusOptions(option.Type);
        UiHelper.FillStrings(cboStatus, statuses, option.Type == ReportType.LaboratorySchedule ? "All days" : "Any status");
        cboStatus.IsEnabled = statuses.Length > 0;
        dpFrom.IsEnabled = dpTo.IsEnabled = ReportGeneratorService.UsesDates(option.Type);
        if (!dpFrom.IsEnabled) { dpFrom.SelectedDate = null; dpTo.SelectedDate = null; }
    }

    private async void Generate_Click(object sender, RoutedEventArgs e)
    {
        if (cboReport.SelectedItem is not ReportOption option) return;
        var table = await UiHelper.TryGetAsync(() => _service.GenerateAsync(option.Type, UiHelper.Selected(cboLab),
            UiHelper.SelectedText(cboStatus), UiHelper.ToDate(dpFrom), UiHelper.ToDate(dpTo)));
        if (table == null) return;
        _current = table;
        _currentTitle = option.Title.Replace(' ', '_');
        grid.SplitByLab = option.Type != ReportType.LaboratorySummary;   // every other report gets one table per laboratory
        grid.DetailOnlyColumns = option.Type switch                      // extra columns appear in the details panel on the right
        {
            ReportType.EquipmentInventory => new[] { "Brand", "Model", "Serial Number", "Acquired", "Cost", "Registered" },
            ReportType.EquipmentCondition or ReportType.EquipmentAvailability => new[] { "Category", "Last Updated" },
            ReportType.TechnicalIssues => new[] { "Equipment", "Reported By", "Assigned To", "Resolved" },
            ReportType.MaintenanceHistory => new[] { "Equipment", "Assigned To", "Report", "Action Taken", "Result", "Cost", "Completed" },
            _ => Array.Empty<string>()
        };
        GridHelper.Bind(grid, table);
        txtSummary.Text = $"{option.Title}: {table.Rows.Count} row(s), generated {DateTime.Now:yyyy-MM-dd HH:mm}";
    }

    private void Export_Click(object sender, RoutedEventArgs e)
    {
        if (_current == null) { UiHelper.Info("Generate a report first."); return; }
        try
        {
            if (CsvExporter.Save(_current, $"{_currentTitle}_{DateTime.Now:yyyyMMdd}")) UiHelper.Info("The report was exported.");
        }
        catch (IOException) { UiHelper.Error("The file could not be written. Is it open in another program?"); }
        catch (UnauthorizedAccessException) { UiHelper.Error("You do not have permission to write to that location."); }
    }
}
