namespace ContactTogetherApi.Dtos;

/// <summary>A row of <c>GET /Admin/GetOrganization</c>: the organization and the name of its main organization.</summary>
public class AdminOrganizationListItemResponse : AdminOrganizationResponse
{
    /// <summary>
    /// Thai name of the main organization (กระทรวง), so that a row can be shown without the rest of the tree.
    /// A main organization's own name. Null when <c>refId</c> points at no row.
    /// </summary>
    public string? RefNameTh { get; set; }
}
