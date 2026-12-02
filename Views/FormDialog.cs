using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using MiniLabMonitoring.Helpers;
using MiniLabMonitoring.Models;

namespace MiniLabMonitoring.Views;

public enum FieldKind { Text, MultiLine, Password, Combo, Choice, Editable, Date, Check, FilePicker, Heading }

// [OOP: Encapsulation] Describes one input field. Properties are init-only (set once when created, never changed afterwards).
// [OOP: Abstraction] Static factory methods (Text, Combo, Date ...) hide how each kind of field is described.
/// <summary>Describes one input of a FormDialog.</summary>
public class FieldSpec
{
    public string Key { get; init; } = "";
    public string Label { get; init; } = "";
    public FieldKind Kind { get; init; }
    public object? Value { get; init; }
    public bool Required { get; init; }
    public bool AllowNone { get; init; }
    public IEnumerable<LookupItem>? Items { get; init; }
    public IEnumerable<string>? Options { get; init; }

    public static FieldSpec Text(string key, string label, string? value = null, bool required = false) =>
        new() { Key = key, Label = label, Kind = FieldKind.Text, Value = value, Required = required };
    public static FieldSpec Multi(string key, string label, string? value = null, bool required = false) =>
        new() { Key = key, Label = label, Kind = FieldKind.MultiLine, Value = value, Required = required };
    public static FieldSpec Password(string key, string label, bool required = true) =>
        new() { Key = key, Label = label, Kind = FieldKind.Password, Required = required };
    /// <summary>Drop-down of id/text pairs; the result is the selected id (int) or null.</summary>
    public static FieldSpec Combo(string key, string label, IEnumerable<LookupItem> items, int? selected = null, bool required = false, bool allowNone = false) =>
        new() { Key = key, Label = label, Kind = FieldKind.Combo, Items = items, Value = selected, Required = required, AllowNone = allowNone };
    /// <summary>Drop-down of fixed strings; the result is the selected string or null.</summary>
    public static FieldSpec Choice(string key, string label, IEnumerable<string> options, string? selected = null, bool required = false, bool allowNone = false) =>
        new() { Key = key, Label = label, Kind = FieldKind.Choice, Options = options, Value = selected, Required = required, AllowNone = allowNone };
    /// <summary>Drop-down that also lets the user type a new value.</summary>
    public static FieldSpec Editable(string key, string label, IEnumerable<string> options, string? value = null, bool required = false) =>
        new() { Key = key, Label = label, Kind = FieldKind.Editable, Options = options, Value = value, Required = required };
    public static FieldSpec Date(string key, string label, DateOnly? value = null, bool required = false) =>
        new() { Key = key, Label = label, Kind = FieldKind.Date, Value = value, Required = required };
    public static FieldSpec Check(string key, string label, bool value) =>
        new() { Key = key, Label = label, Kind = FieldKind.Check, Value = value };
    /// <summary>A category title inside a long form, e.g. "Identification" or "Purchase". It collects no value.</summary>
    public static FieldSpec Heading(string text) =>
        new() { Key = "_heading_" + text, Label = text, Kind = FieldKind.Heading };
    public static FieldSpec FilePicker(string key, string label) =>
        new() { Key = key, Label = label, Kind = FieldKind.FilePicker };
}

// [OOP: Abstraction] Extension methods that read typed values (string, int, bool, date) out of the form result.
public static class FormValues
{
    public static string? Str(this Dictionary<string, object?> v, string key) => v.TryGetValue(key, out var o) ? o as string : null;
    public static int? Int(this Dictionary<string, object?> v, string key) => v.TryGetValue(key, out var o) && o is int i ? i : null;
    public static bool Bool(this Dictionary<string, object?> v, string key) => v.TryGetValue(key, out var o) && o is true;
    public static DateOnly? Date(this Dictionary<string, object?> v, string key) => v.TryGetValue(key, out var o) && o is DateOnly d ? d : null;
}

// [OOP: Inheritance] FormDialog inherits from WPF's Window, so it gets all window behaviour for free and only adds
// 'build input fields from a list and call a save method'. Business rules are NOT here: the caller passes in what to do on Save.
/// <summary>
/// A pop-up form built from FieldSpec objects. The window stays open until the save callback succeeds,
/// so a validation message never makes the user retype everything.
/// </summary>
public class FormDialog : Window
{
    private const string NoneText = "(none)";
    private readonly List<(FieldSpec Spec, Func<object?> Read)> _fields = new();
    private readonly Func<Dictionary<string, object?>, Task<bool>> _onSave;
    private readonly Button _ok;

    public FormDialog(Window? owner, string title, IEnumerable<FieldSpec> fields,
                      Func<Dictionary<string, object?>, Task<bool>> onSave, string okText, string? intro)
    {
        _onSave = onSave;
        Title = title;
        Owner = owner;
        WindowStartupLocation = owner == null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner;
        FontFamily = new FontFamily("Segoe UI");
        FontSize = 15;
        Width = 640;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        Background = (Brush)Application.Current.FindResource("BackgroundBrush");

        var panel = new StackPanel { Margin = new Thickness(36, 30, 36, 10) };
        if (intro != null)
            panel.Children.Add(new TextBlock { Text = intro, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12),
                                               Foreground = (Brush)Application.Current.FindResource("MutedBrush") });

        foreach (var f in fields) AddField(panel, f);

        _ok = new Button { Content = okText, Style = (Style)Application.Current.FindResource("PrimaryButton"), MinWidth = 120 };
        _ok.Click += OnOk;
        var cancel = new Button { Content = "Cancel", Style = (Style)Application.Current.FindResource("SecondaryButton"), IsCancel = true, MinWidth = 120 };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(36, 14, 36, 28) };
        buttons.Children.Add(_ok);
        buttons.Children.Add(cancel);

        var root = new StackPanel();
        root.Children.Add(new ScrollViewer { Content = panel, MaxHeight = 680, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        root.Children.Add(buttons);
        Content = root;
    }

    private void AddField(StackPanel panel, FieldSpec f)
    {
        var margin = new Thickness(0, 0, 0, 20);
        if (f.Kind == FieldKind.Heading)
        {
            panel.Children.Add(new TextBlock { Text = f.Label.ToUpperInvariant(), FontSize = 13, FontWeight = FontWeights.Bold,
                                               Foreground = (Brush)Application.Current.FindResource("TealBrush"), Margin = new Thickness(0, 14, 0, 8) });
            panel.Children.Add(new Border { Height = 1, Background = (Brush)Application.Current.FindResource("LineBrush"), Margin = new Thickness(0, 0, 0, 18) });
            return;
        }
        if (f.Kind == FieldKind.Check)
        {
            var check = new CheckBox { Content = f.Label, IsChecked = f.Value is true, Margin = new Thickness(0, 6, 0, 20) };
            panel.Children.Add(check);
            _fields.Add((f, () => check.IsChecked == true));
            return;
        }

        panel.Children.Add(new TextBlock { Text = f.Label + (f.Required ? " *" : ""), FontSize = 14, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 6) });

        FrameworkElement control;
        Func<object?> read;
        switch (f.Kind)
        {
            case FieldKind.Password:
            {
                var pb = new PasswordBox { Padding = new Thickness(12, 10, 12, 10) };
                control = pb;
                read = () => string.IsNullOrEmpty(pb.Password) ? null : pb.Password;
                break;
            }
            case FieldKind.MultiLine:
            {
                var tb = new TextBox { Text = f.Value as string ?? "", AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Height = 110,
                                       VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(12, 10, 12, 10) };
                control = tb;
                read = () => string.IsNullOrWhiteSpace(tb.Text) ? null : tb.Text.Trim();
                break;
            }
            case FieldKind.Combo:
            {
                var list = new List<LookupItem>();
                if (f.AllowNone) list.Add(new LookupItem(0, NoneText));
                list.AddRange(f.Items ?? Array.Empty<LookupItem>());
                var cb = new ComboBox { ItemsSource = list, DisplayMemberPath = "Text", SelectedValuePath = "Id", Padding = new Thickness(12, 10, 12, 10) };
                if (f.Value is int id) cb.SelectedValue = id;
                else if (f.AllowNone) cb.SelectedValue = 0;
                control = cb;
                read = () => cb.SelectedValue is int v && v != 0 ? v : null;
                break;
            }
            case FieldKind.Choice:
            {
                var list = new List<string>();
                if (f.AllowNone) list.Add(NoneText);
                list.AddRange(f.Options ?? Array.Empty<string>());
                var cb = new ComboBox { ItemsSource = list, Padding = new Thickness(12, 10, 12, 10) };
                if (f.Value is string s && list.Contains(s)) cb.SelectedItem = s;
                else if (f.AllowNone) cb.SelectedItem = NoneText;
                control = cb;
                read = () => cb.SelectedItem is string v && v != NoneText ? v : null;
                break;
            }
            case FieldKind.Editable:
            {
                var cb = new ComboBox { ItemsSource = (f.Options ?? Array.Empty<string>()).ToList(), IsEditable = true, Text = f.Value as string ?? "", Padding = new Thickness(12, 10, 12, 10) };
                control = cb;
                read = () => string.IsNullOrWhiteSpace(cb.Text) ? null : cb.Text.Trim();
                break;
            }
            case FieldKind.Date:
            {
                var dp = new DatePicker { SelectedDate = f.Value is DateOnly d ? d.ToDateTime(TimeOnly.MinValue) : null };
                control = dp;
                read = () => dp.SelectedDate is DateTime dt ? DateOnly.FromDateTime(dt) : null;
                break;
            }
            case FieldKind.FilePicker:
            {
                var grid = new Grid();
                grid.ColumnDefinitions.Add(new ColumnDefinition());
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var tb = new TextBox { IsReadOnly = true, Padding = new Thickness(12, 10, 12, 10) };
                var browse = new Button { Content = "Browse...", Style = (Style)Application.Current.FindResource("SecondaryButton"), Margin = new Thickness(8, 0, 0, 0) };
                browse.Click += (s, e) =>
                {
                    var dlg = new OpenFileDialog { Filter = "Images (*.jpg;*.jpeg;*.png;*.gif;*.bmp)|*.jpg;*.jpeg;*.png;*.gif;*.bmp" };
                    if (dlg.ShowDialog() == true) tb.Text = dlg.FileName;
                };
                Grid.SetColumn(browse, 1);
                grid.Children.Add(tb);
                grid.Children.Add(browse);
                control = grid;
                read = () => string.IsNullOrWhiteSpace(tb.Text) ? null : tb.Text;
                break;
            }
            default:
            {
                var tb = new TextBox { Text = f.Value as string ?? "", Padding = new Thickness(12, 10, 12, 10) };
                control = tb;
                read = () => string.IsNullOrWhiteSpace(tb.Text) ? null : tb.Text.Trim();
                break;
            }
        }
        control.Margin = margin;
        panel.Children.Add(control);
        _fields.Add((f, read));
    }

    private async void OnOk(object sender, RoutedEventArgs e)
    {
        var values = new Dictionary<string, object?>();
        foreach (var (spec, read) in _fields)
        {
            object? v = read();
            if (spec.Required && v == null)
            {
                UiHelper.Warn($"\"{spec.Label}\" is required.");
                return;
            }
            values[spec.Key] = v;
        }

        _ok.IsEnabled = false;
        bool close;
        try { close = await UiHelper.TryGetAsync(() => _onSave(values)); }
        finally { _ok.IsEnabled = true; }
        if (close) DialogResult = true;
    }

    // ---- convenient entry points ----
    public static bool Show(DependencyObject? owner, string title, IEnumerable<FieldSpec> fields,
                            Func<Dictionary<string, object?>, Task<bool>> onSave, string okText = "Save", string? intro = null) =>
        new FormDialog(owner == null ? null : Window.GetWindow(owner), title, fields, onSave, okText, intro).ShowDialog() == true;

    public static bool Show(DependencyObject? owner, string title, IEnumerable<FieldSpec> fields,
                            Func<Dictionary<string, object?>, Task> onSave, string okText = "Save", string? intro = null) =>
        Show(owner, title, fields, async v => { await onSave(v); return true; }, okText, intro);
}
