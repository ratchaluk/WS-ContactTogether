namespace ContactTogetherApi.Dtos;

/// <summary>A row of <c>TblPage</c>, disabled ones included, for the admin page's Page menu.</summary>
public class AdminPageResponse
{
    public string Id { get; set; } = string.Empty;

    /// <summary><c>TblPage.PageFileName</c>, the code the API and the frontend know the page by.</summary>
    public string Code { get; set; } = string.Empty;

    public string NameTh { get; set; } = string.Empty;

    public string NameEn { get; set; } = string.Empty;

    /// <summary><c>T</c> for the admin tab and its sub-menus.</summary>
    public string PageAdmin { get; set; } = string.Empty;

    /// <summary><c>T</c> or <c>F</c>.</summary>
    public string IsEnable { get; set; } = string.Empty;
}
