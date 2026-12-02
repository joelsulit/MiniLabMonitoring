using MiniLabMonitoring.Models;

namespace MiniLabMonitoring.Helpers;

// [OOP: Encapsulation] The signed-in user is kept in a static class with a PRIVATE setter: only SignIn/SignOut can change it.
// [OOP: Polymorphism] CurrentUser is typed as the base class User, but holds an Admin, VitsOfficer, TechnicalOfficer or Viewer.
/// <summary>Holds the signed-in user and the laboratories that user may access.</summary>
public static class Session
{
    public static User? CurrentUser { get; private set; }

    /// <summary>null means "all laboratories" (administrator). An empty array means no laboratory yet.</summary>
    public static int[]? LabIds { get; private set; }

    public static void SignIn(User user, int[] assignedLabIds)
    {
        CurrentUser = user;
        LabIds = user is Admin ? null : assignedLabIds;
    }

    public static void SignOut()
    {
        CurrentUser = null;
        LabIds = null;
    }

    public static bool CanAccessLab(int laboratoryId) => LabIds == null || LabIds.Contains(laboratoryId);
}
