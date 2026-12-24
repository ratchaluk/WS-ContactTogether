using System.ComponentModel.DataAnnotations;

namespace ContactTogetherApi.Dtos;

/// <summary>Body of <c>PUT /Admin/UpdateRolePage</c>: the role's rights on every enabled page after the update.</summary>
public class UpdateRolePageRequest
{
    /// <summary><c>TblRole.Id</c>.</summary>
    [Required]
    [MaxLength(50)]
    public string? RoleId { get; set; }

    /// <summary>A page left out loses its row. An empty list takes every right away.</summary>
    [Required]
    public List<UpdateRolePageItem>? Pages { get; set; }
}

/// <summary>The flags of one page, each <c>T</c> or <c>F</c>.</summary>
public class UpdateRolePageItem
{
    /// <summary>An enabled <c>TblPage.Id</c>.</summary>
    [Required]
    [MaxLength(50)]
    public string? PageId { get; set; }

    [Required]
    [RegularExpression("^[TF]$")]
    public string? IsOpen { get; set; }

    [Required]
    [RegularExpression("^[TF]$")]
    public string? IsInsert { get; set; }

    [Required]
    [RegularExpression("^[TF]$")]
    public string? IsUpdate { get; set; }

    [Required]
    [RegularExpression("^[TF]$")]
    public string? IsDelete { get; set; }

    [Required]
    [RegularExpression("^[TF]$")]
    public string? IsSearch { get; set; }

    [Required]
    [RegularExpression("^[TF]$")]
    public string? IsDownload { get; set; }

    [Required]
    [RegularExpression("^[TF]$")]
    public string? IsPrint { get; set; }

    [Required]
    [RegularExpression("^[TF]$")]
    public string? IsAdmin { get; set; }
}
