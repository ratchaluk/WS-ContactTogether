namespace ContactTogetherApi.Dtos;

/// <summary>A row of <c>TblUserGroup</c>, disabled ones included, for the admin page's กลุ่ม menu.</summary>
public class GroupResponse
{
    /// <summary><c>TblUserGroup.GroupId</c> as text, like <see cref="EmployeeGroupResponse"/>.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>The main group's id. A main group points at itself (<c>refId == id</c>).</summary>
    public string RefId { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    /// <summary><c>T</c> or <c>F</c>.</summary>
    public string IsDefault { get; set; } = string.Empty;

    /// <summary><c>T</c> or <c>F</c> (<c>TblUserGroup.Enable</c>).</summary>
    public string IsEnable { get; set; } = string.Empty;
}
