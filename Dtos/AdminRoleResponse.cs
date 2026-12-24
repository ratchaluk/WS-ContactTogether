namespace ContactTogetherApi.Dtos;

/// <summary>A row of <c>TblRole</c>, disabled ones included, for the admin page's Role menu.</summary>
public class AdminRoleResponse
{
    public string Id { get; set; } = string.Empty;

    public string NameTh { get; set; } = string.Empty;

    public string? NameEn { get; set; }

    /// <summary>A <c>TblLevel.Id</c> of type <c>SECRET</c>.</summary>
    public string LevelSecretId { get; set; } = string.Empty;

    /// <summary>Null when <see cref="LevelSecretId"/> matches no level.</summary>
    public string? LevelSecretName { get; set; }

    /// <summary><c>T</c> or <c>F</c>. At most one row is <c>T</c>.</summary>
    public string IsDefault { get; set; } = string.Empty;

    /// <summary><c>T</c> or <c>F</c>. Stored only: it gives no rights, those are in <c>TblRolePage</c>.</summary>
    public string IsAdmin { get; set; } = string.Empty;

    /// <summary><c>T</c> or <c>F</c>.</summary>
    public string IsEnable { get; set; } = string.Empty;

    /// <summary>Enabled employees with this role. It can be disabled only when this is 0.</summary>
    public int EmployeeCount { get; set; }
}
