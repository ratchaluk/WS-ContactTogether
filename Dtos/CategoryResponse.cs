namespace ContactTogetherApi.Dtos;

/// <summary>
/// An enabled <c>TblCategory</c> row, as <c>GET /ListOfValues/GetCategory</c> returns it. The list mixes all three
/// <see cref="CategoryType"/> sets (<c>SERVICE</c>, <c>CONTACT</c>, <c>ACTIVITY</c>). Categories form a hierarchy, so
/// <see cref="RefId"/> is the parent category's id; a top-level category points at itself.
/// </summary>
public class CategoryResponse
{
    public string Id { get; set; } = string.Empty;

    public string RefId { get; set; } = string.Empty;

    public string NameTh { get; set; } = string.Empty;

    public string? NameEn { get; set; }

    public string CategoryType { get; set; } = string.Empty;
}
