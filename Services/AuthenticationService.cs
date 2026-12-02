using System.Security.Cryptography;
using System.Text;
using MiniLabMonitoring.Configuration;
using MiniLabMonitoring.Helpers;
using MiniLabMonitoring.Models;
using MiniLabMonitoring.Repositories;

namespace MiniLabMonitoring.Services;

// [OOP: Structure] SERVICE LAYER. LoginWindow only passes the typed text here; the sign-in rules live in this class:
// checking the BCrypt hash, the account state, and building the right User subclass. No SQL here (that is the repository's job).
public class AuthenticationService
{
    private readonly UserRepository _users = new();

    public async Task<bool> AdminSetupPendingAsync() => await _users.CountAdminsWithoutPasswordAsync() > 0;

    /// <summary>First run: sets the administrator password, but only for someone who knows the configured setup code.</summary>
    public async Task CompleteAdminSetupAsync(string setupCode, string newPassword)
    {
        if (string.IsNullOrWhiteSpace(AppSettings.SetupCode))
            throw new BusinessRuleException("No setup code is configured. Set \"Setup\": { \"Code\": ... } in appsettings.json (or the PLV_SETUP_CODE environment variable) and try again.");
        bool match = CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(setupCode), Encoding.UTF8.GetBytes(AppSettings.SetupCode));
        if (!match) throw new BusinessRuleException("The setup code is not correct.");

        ValidationHelper.ValidatePassword(newPassword);
        int changed = await _users.SetFirstAdminPasswordAsync(PasswordHelper.Hash(newPassword));
        if (changed == 0) throw new BusinessRuleException("The administrator account is already set up.");
        await ActivityLogRepository.LogAsync("ADMIN_SETUP", details: "First-time administrator password was set");
    }

    public async Task<User> LoginAsync(string username, string password)
    {
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password))
            throw new BusinessRuleException("Enter your username and password.");

        var rec = await _users.GetByUsernameAsync(username.Trim());

        if (rec == null)
        {
            await ActivityLogRepository.LogAsync("LOGIN_FAILED", details: "Failed login attempt for an unknown username");
            throw new BusinessRuleException("Invalid username or password.");
        }
        if (rec.PasswordHash == null)
        {
            if (rec.IsActive) throw new BusinessRuleException("This account has not been set up yet. Ask the System Administrator to reset your password.");
            throw new BusinessRuleException("Invalid username or password.");
        }
        if (!PasswordHelper.Verify(password, rec.PasswordHash))
        {
            await ActivityLogRepository.LogAsync("LOGIN_FAILED", "user", rec.UserId, details: $"Failed login attempt for user id {rec.UserId}");
            throw new BusinessRuleException("Invalid username or password.");
        }
        if (!rec.IsActive || rec.RoleName == null)
            throw new BusinessRuleException("Your account is inactive or waiting for a role assignment. Please contact the System Administrator.");

        // [OOP: Polymorphism] The factory returns an Admin, VitsOfficer, TechnicalOfficer or Viewer, but we hold it in a plain 'User' variable.
        // From here on the program never asks 'which role?', it just calls user.HasPermission(...).
        var user = User.Create(rec.RoleName, rec.UserId, rec.Username, rec.FirstName, rec.MiddleInitial, rec.LastName,
                               rec.Suffix, rec.PositionTitle, rec.MustChange)
                   ?? throw new BusinessRuleException("Your account has an unknown role.");

        int[] labs = await _users.GetLabIdsAsync(rec.UserId);
        Session.SignIn(user, labs);
        await _users.TouchLoginAsync(rec.UserId);
        await ActivityLogRepository.LogAsync("LOGIN", "user", rec.UserId, details: $"{user.RoleName} signed in");
        return user;
    }

    public async Task ChangeOwnPasswordAsync(string newPassword)
    {
        var user = Session.CurrentUser ?? throw new UnauthorizedAccessException("Please sign in first.");
        ValidationHelper.ValidatePassword(newPassword);
        await _users.SetPasswordAsync(user.UserId, PasswordHelper.Hash(newPassword), false, "PASSWORD_CHANGED");
    }

    public async Task LogoutAsync()
    {
        if (Session.CurrentUser == null) return;
        await ActivityLogRepository.LogAsync("LOGOUT", "user", Session.CurrentUser.UserId, details: "Signed out");
    }
}
