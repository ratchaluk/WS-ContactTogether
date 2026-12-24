namespace ContactTogetherApi.Auth;

/// <summary>Bound from the "Permissions" configuration section.</summary>
public class PermissionSettings
{
    public const string SectionName = "Permissions";

    /// <summary>
    /// <c>false</c>: a call without the right goes through and is only logged, so the rights can be checked
    /// before anyone is locked out. <c>true</c>: it gets 403. Turn it on after
    /// docs/sql/patch-role-permission.sql has run; before that, QA has no rights at all. Actions marked
    /// <see cref="RequirePageAttribute.AlwaysEnforce"/> answer 403 either way.
    /// </summary>
    public bool Enforce { get; set; }
}
