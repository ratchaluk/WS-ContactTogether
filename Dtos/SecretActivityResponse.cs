namespace ContactTogetherApi.Dtos;

/// <summary>
/// A <c>TblActivity</c> row (an operation of a service) for <c>GET /Admin/Secret/Service</c>, disabled ones
/// included: every column as stored except the attachment bytes, and next to each id the name it points at.
/// </summary>
public class SecretActivityResponse
{
    public Guid Id { get; set; }
    public string ServiceId { get; set; } = null!;
    public int Line { get; set; }
    public string Code { get; set; } = null!;

    /// <summary><c>TblContact.ID</c> of the call.</summary>
    public string? ContactId { get; set; }
    /// <summary><c>TblContact.ContactDetail</c> (the caller's number). Null when <c>ContactId</c> matches no row.</summary>
    public string? ContactDetail { get; set; }

    public string CategoryId { get; set; } = null!;
    public string? CategoryName { get; set; }

    public string StatusId { get; set; } = null!;
    public string? StatusName { get; set; }
    public string? StatusIsType { get; set; }

    public DateTime DateOpened { get; set; }
    public DateTime? DateClosed { get; set; }

    public string Summary { get; set; } = null!;
    public string? Detail { get; set; }

    public string? FileName { get; set; }
    /// <summary>Whether <c>Attachment</c> holds bytes (they are not sent).</summary>
    public bool HasAttachment { get; set; }

    public string? OwnerId { get; set; }
    public string? OwnerName { get; set; }

    /// <summary><c>TblUserGroup.GroupId</c> as text.</summary>
    public string? GroupId { get; set; }
    public string? GroupName { get; set; }

    public string IsReceived { get; set; } = null!;
    public string IsEnable { get; set; } = null!;

    public string CreatedBy { get; set; } = null!;
    public string? CreatedByName { get; set; }
    public DateTime Created { get; set; }
    public string UpdatedBy { get; set; } = null!;
    public string? UpdatedByName { get; set; }
    public DateTime Updated { get; set; }
}
