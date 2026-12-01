using System.ComponentModel.DataAnnotations;

namespace ContactTogetherApi.Dtos;

/// <summary>
/// Payload of <c>PUT /UserManagement/UpdateEmployee</c>. It replaces every editable column of the
/// employee, so a field left out is stored as null (or its default, for <see cref="DefaultLanguage"/>,
/// <see cref="DefaultRowPerPage"/> and <see cref="IsEnable"/>). The exception is
/// <see cref="GroupIds"/>: left out, the groups are kept. The user name, password and picture are not edited
/// here. Lengths match the <c>TblEmployee</c> columns.
/// </summary>
public class UpdateEmployeeRequest
{
    /// <summary><c>TblGender.Id</c>.</summary>
    [Required]
    [MaxLength(50)]
    public string GenderId { get; set; } = string.Empty;

    [MaxLength(50)]
    public string? SalutationTh { get; set; }

    [Required]
    [MaxLength(50)]
    public string FirstnameTh { get; set; } = string.Empty;

    [MaxLength(50)]
    public string? LastnameTh { get; set; }

    [MaxLength(50)]
    public string? SalutationEn { get; set; }

    /// <summary>The column is <c>NOT NULL</c>; omitted is stored as an empty string.</summary>
    [MaxLength(50)]
    public string? FirstnameEn { get; set; }

    [MaxLength(50)]
    public string? LastnameEn { get; set; }

    /// <summary>Null clears it.</summary>
    public DateTime? Birthdate { get; set; }

    [MaxLength(200)]
    public string? ContactDetail { get; set; }

    [MaxLength(150)]
    public string? Position { get; set; }

    /// <summary>Null keeps the current value.</summary>
    public DateTime? DateHire { get; set; }

    /// <summary>Null means the account never expires.</summary>
    public DateTime? DateExpire { get; set; }

    /// <summary><c>TblRole.Id</c>.</summary>
    [Required]
    [MaxLength(50)]
    public string RoleId { get; set; } = string.Empty;

    /// <summary><c>TblOrganization.Id</c>. Optional - the column is nullable.</summary>
    [MaxLength(50)]
    public string? OrganizationId { get; set; }

    /// <summary><c>T</c> = Thai, <c>E</c> = English, the two values the legacy application offers.</summary>
    [RegularExpression("^[TE]$")]
    public string DefaultLanguage { get; set; } = "T";

    [Range(1, 1000)]
    public int DefaultRowPerPage { get; set; } = 100;

    /// <summary><c>T</c> = enabled, <c>F</c> = disabled (cannot log in).</summary>
    [RegularExpression("^[TF]$")]
    public string IsEnable { get; set; } = "T";

    /// <summary>
    /// The employee's groups after the update, as <c>TblUserGroup.GroupId</c>s. Null keeps the current ones,
    /// an empty list removes them all.
    /// </summary>
    public List<string?>? GroupIds { get; set; }
}
