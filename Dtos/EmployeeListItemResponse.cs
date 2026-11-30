namespace ContactTogetherApi.Dtos;

/// <summary>
/// One row of <c>GET /UserManagement/GetAllEmployee</c>: only what the admin table shows. Personal data
/// (birth date, contact detail, …) is left to <c>GetEmployeeById</c>, which loads one employee.
/// </summary>
public class EmployeeListItemResponse
{
    public string? Id { get; set; }

    public string? UserName { get; set; }

    public string? SalutationTh { get; set; }

    public string? FirstnameTh { get; set; }

    public string? LastnameTh { get; set; }

    public string? Position { get; set; }

    public string? RoleId { get; set; }

    /// <summary><c>TblRole.NameTh</c>, also for a disabled role. Null when the role does not exist.</summary>
    public string? RoleNameTh { get; set; }

    /// <summary><c>T</c> or <c>F</c>.</summary>
    public string? IsEnable { get; set; }

    /// <summary>The employee's groups by name, empty when there are none.</summary>
    public IReadOnlyList<EmployeeGroupItemResponse> Groups { get; set; } = [];
}
