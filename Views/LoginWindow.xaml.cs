using System.Windows;
using MiniLabMonitoring.Helpers;
using MiniLabMonitoring.Services;

namespace MiniLabMonitoring.Views;

// [OOP: Inheritance] Every screen inherits from a WPF base class (Window or UserControl).
// [OOP: Structure] UI ONLY: reads the typed text, calls AuthenticationService, shows the result. No password logic here.
public partial class LoginWindow : Window
{
    private readonly AuthenticationService _auth = new();
    private bool _authenticated;

    public LoginWindow()
    {
        InitializeComponent();
        Loaded += (s, e) => txtUsername.Focus();
        Closed += (s, e) => { if (!_authenticated) Application.Current.Shutdown(); };
    }

    private async void Login_Click(object sender, RoutedEventArgs e)
    {
        txtError.Text = "";
        btnLogin.IsEnabled = false;
        try
        {
            var user = await _auth.LoginAsync(txtUsername.Text, txtPassword.Password);

            if (user.MustChangePassword)
            {
                bool changed = FormDialog.Show(this, "Change Your Password", new[]
                {
                    FieldSpec.Password("pw", "New password"),
                    FieldSpec.Password("pw2", "Confirm new password")
                }, async v =>
                {
                    ValidationHelper.RequirePasswordsMatch(v.Str("pw"), v.Str("pw2"));
                    await _auth.ChangeOwnPasswordAsync(v.Str("pw")!);
                }, "Change password", "Your password was set by an administrator. Choose a new one to continue (at least 8 characters, letters and numbers).");

                if (!changed)
                {
                    await _auth.LogoutAsync();
                    Session.SignOut();
                    txtError.Text = "You must change your password before you can continue.";
                    return;
                }
            }

            _authenticated = true;
            new MainWindow().Show();
            Close();
        }
        catch (BusinessRuleException ex)
        {
            txtError.Text = ex.Message;
            txtPassword.Clear();
        }
        catch (Exception ex)
        {
            await UiHelper.TryAsync(() => throw ex);   // shows the standard friendly message
        }
        finally
        {
            btnLogin.IsEnabled = true;
        }
    }

    private void Exit_Click(object sender, RoutedEventArgs e) => Close();
}
