using System.Data;
using MiniLabMonitoring.Helpers;
using MiniLabMonitoring.Models;
using MiniLabMonitoring.Repositories;

namespace MiniLabMonitoring.Services;

public record UserInput(string Username, string FirstName, string? MiddleInitial, string LastName, string? Suffix,
                        string? PositionTitle, int? RoleId, bool IsActive);

// [OOP: Structure] SERVICE LAYER for user management. Every public method starts with a permission check,
// then applies business rules (e.g. the last administrator cannot be deactivated) before the repository saves anything.
public class UserService
{
    private readonly UserRepository _repo = new();

    public Task<DataTable> SearchAsync(string? q, int? roleId, string? status)
    {
        PermissionHelper.Require(Permission.ManageUsers);
        return _repo.SearchAsync(q, roleId, status);
    }

    public Task<List<LookupItem>> GetRolesAsync()
    {
        PermissionHelper.Require(Permission.ManageUsers);
        return _repo.GetRolesAsync();
    }

    public Task<LoginRecord?> GetAsync(int id)
    {
        PermissionHelper.Require(Permission.ManageUsers);
        return _repo.GetByIdAsync(id);
    }

    /// <summary>Creates the account with a one-time password and returns it so the administrator can hand it over.</summary>
    public async Task<string> CreateAsync(UserInput input)
    {
        PermissionHelper.Require(Permission.ManageUsers);
        var clean = Normalize(input);
        string username = ValidationHelper.ValidateUsername(input.Username);
        if (await _repo.UsernameExistsAsync(username)) throw new BusinessRuleException("That username is already taken.");
        if (clean.IsActive && clean.RoleId == null) throw new BusinessRuleException("Choose a role before activating an account.");

        string temp = PasswordHelper.GenerateTemporaryPassword();
        await _repo.InsertAsync(username, PasswordHelper.Hash(temp), clean.FirstName, clean.MiddleInitial, clean.LastName,
                                clean.Suffix, clean.PositionTitle, clean.RoleId, clean.IsActive);
        return temp;
    }

    public async Task UpdateAsync(int id, UserInput input)
    {
        PermissionHelper.Require(Permission.ManageUsers);
        var clean = Normalize(input);
        if (clean.IsActive && clean.RoleId == null) throw new BusinessRuleException("Choose a role before activating an account.");

        var existing = await _repo.GetByIdAsync(id) ?? throw new BusinessRuleException("User not found.");
        var roles = await _repo.GetRolesAsync();
        string? newRole = roles.FirstOrDefault(r => r.Id == clean.RoleId)?.Text;
        bool wasActiveAdmin = existing.IsActive && existing.RoleName == RoleNames.Admin;
        bool staysActiveAdmin = clean.IsActive && newRole == RoleNames.Admin;

        if (id == Session.CurrentUser?.UserId && (!clean.IsActive || newRole != existing.RoleName))
            throw new BusinessRuleException("You cannot change your own role or deactivate your own account.");
        if (wasActiveAdmin && !staysActiveAdmin && await _repo.CountActiveAdminsAsync() <= 1)
            throw new BusinessRuleException("There must always be at least one active System Administrator.");

        await _repo.UpdateAsync(id, clean.FirstName, clean.MiddleInitial, clean.LastName, clean.Suffix, clean.PositionTitle, clean.RoleId, clean.IsActive);
    }

    public async Task ToggleActiveAsync(int id)
    {
        PermissionHelper.Require(Permission.ManageUsers);
        var existing = await _repo.GetByIdAsync(id) ?? throw new BusinessRuleException("User not found.");
        if (id == Session.CurrentUser?.UserId) throw new BusinessRuleException("You cannot deactivate your own account.");

        if (existing.IsActive)
        {
            if (existing.RoleName == RoleNames.Admin && await _repo.CountActiveAdminsAsync() <= 1)
                throw new BusinessRuleException("There must always be at least one active System Administrator.");
            await _repo.SetActiveAsync(id, false);       // accounts are deactivated, never deleted, so history stays intact
        }
        else
        {
            if (existing.RoleName == null) throw new BusinessRuleException("Assign a role first (Edit), then activate the account.");
            await _repo.SetActiveAsync(id, true);
        }
    }

    public async Task<string> ResetPasswordAsync(int id)
    {
        PermissionHelper.Require(Permission.ManageUsers);
        _ = await _repo.GetByIdAsync(id) ?? throw new BusinessRuleException("User not found.");
        string temp = PasswordHelper.GenerateTemporaryPassword();
        await _repo.SetPasswordAsync(id, PasswordHelper.Hash(temp), true, "PASSWORD_RESET");
        return temp;
    }

    public Task<int[]> GetLabAccessAsync(int id)
    {
        PermissionHelper.Require(Permission.ManageUsers);
        return _repo.GetLabIdsAsync(id);
    }

    public Task SetLabAccessAsync(int id, int[] labIds)
    {
        PermissionHelper.Require(Permission.ManageUsers);
        return _repo.SetLabsAsync(id, labIds);
    }

    public Task<DataTable> GetActivityAsync(int id)
    {
        PermissionHelper.Require(Permission.ManageUsers);
        return _repo.GetActivityAsync(id);
    }

    private static UserInput Normalize(UserInput i) => i with
    {
        FirstName = ValidationHelper.Required(i.FirstName, "First name", 100),
        LastName = ValidationHelper.Required(i.LastName, "Last name", 100),
        MiddleInitial = ValidationHelper.Optional(i.MiddleInitial, "Middle initial", 5),
        Suffix = ValidationHelper.Optional(i.Suffix, "Suffix", 10),
        PositionTitle = ValidationHelper.Optional(i.PositionTitle, "Position", 100)
    };
}
