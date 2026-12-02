using System.Text.Json;
using System.Windows;
using MiniLabMonitoring.Configuration;
using MiniLabMonitoring.Data;
using MiniLabMonitoring.Helpers;
using MiniLabMonitoring.Services;
using MiniLabMonitoring.Views;

namespace MiniLabMonitoring;

// [OOP: Inheritance] App inherits from WPF's Application. OnStartup is OVERRIDDEN to run our own start-up steps
// (load settings, check the database, first-time admin setup, show the login window).
public partial class App : Application
{
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += (s, args) =>
        {
            System.Diagnostics.Debug.WriteLine(args.Exception);
            UiHelper.Error("An unexpected error occurred. The action was not completed.");
            args.Handled = true;
        };

        try
        {
            AppSettings.Load();

            var (ok, message) = await DatabaseInitializer.CheckAsync();
            if (!ok)
            {
                MessageBox.Show(message, "Database problem", MessageBoxButton.OK, MessageBoxImage.Error);
                Shutdown();
                return;
            }

            var auth = new AuthenticationService();
            if (await auth.AdminSetupPendingAsync() && !RunFirstTimeSetup(auth))
            {
                Shutdown();
                return;
            }

            new LoginWindow().Show();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
            // Show WHAT failed so the problem can be fixed. (Exception messages never contain the database password.)
            string detail = ex is JsonException
                ? "appsettings.json is not valid JSON. Check the commas and quotes, and escape any backslash (\\) or quote (\") inside the password."
                : $"{ex.GetType().Name}: {ex.Message}";
            MessageBox.Show($"The application could not start.\n\n{detail}\n\nCheck appsettings.json, and that the database is reachable and the SQL scripts were run.",
                "Startup error", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown();
        }
    }

    /// <summary>
    /// First run only: the administrator account exists but has no password yet.
    /// The person must know the setup code configured on this computer (appsettings.json or PLV_SETUP_CODE).
    /// </summary>
    private static bool RunFirstTimeSetup(AuthenticationService auth)
    {
        var fields = new[]
        {
            FieldSpec.Password("code", "Setup code (from appsettings.json)", true),
            FieldSpec.Password("pw", "New administrator password", true),
            FieldSpec.Password("pw2", "Confirm password", true)
        };
        return FormDialog.Show(null, "First-time Administrator Setup", fields, async v =>
        {
            ValidationHelper.RequirePasswordsMatch(v.Str("pw"), v.Str("pw2"));
            await auth.CompleteAdminSetupAsync(v.Str("code")!, v.Str("pw")!);
        }, "Set password",
        "Set the password for the System Administrator account (joel.sulit). Use at least 8 characters with letters and numbers.");
    }
}
