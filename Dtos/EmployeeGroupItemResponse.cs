namespace ContactTogetherApi.Dtos;

/// <summary>A group an employee belongs to (<c>TblEmployeeGroup</c>), disabled groups included.</summary>
public class EmployeeGroupItemResponse
{
    /// <summary><c>TblUserGroup.GroupId</c> as text; send it back in <c>groupIds</c>.</summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>The main group's id. A main group points at itself (<c>refId == id</c>).</summary>
    public string RefId { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    /// <summary><c>T</c> or <c>F</c> (<c>TblUserGroup.Enable</c>).</summary>
    public string IsEnable { get; set; } = string.Empty;
}
