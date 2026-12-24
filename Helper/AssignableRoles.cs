using ContactTogetherApi.Data;
using ContactTogetherApi.Models;

namespace ContactTogetherApi.Helper;

/// <summary>
/// The legacy rule for handing out roles (<c>Admin/Employee.aspx</c>): nobody can give a role whose secrecy level
/// is above that of their own role, so a lower role cannot create a higher one.
/// </summary>
public static class AssignableRoles
{
    /// <summary>
    /// Roles whose <c>TblLevel.Multiplier</c> is not above that of <paramref name="callerRoleId"/>. A role
    /// without a SECRET level (its <c>LevelSecretId</c> matches no row) cannot be given, nor give any.
    /// Includes disabled roles.
    /// </summary>
    public static IQueryable<TblRole> For(ApplicationDbContext db, string? callerRoleId) =>
        from role in db.TblRoles
        join level in db.TblLevels on role.LevelSecretId equals level.Id
        from callerRole in db.TblRoles
        join callerLevel in db.TblLevels on callerRole.LevelSecretId equals callerLevel.Id
        where callerRole.Id == callerRoleId
            && callerRole.IsEnable == "T"
            && level.LevelType == LevelTypes.Secret
            && callerLevel.LevelType == LevelTypes.Secret
            && level.Multiplier <= callerLevel.Multiplier
        select role;
}
