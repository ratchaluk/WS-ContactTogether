namespace ContactTogetherApi.Dtos;

/// <summary>
/// A <c>TblService</c> row for <c>/Admin/Secret/*</c>: every column as stored (dates are Thai local time, not
/// converted), and next to each id the name it points at. A name is null when its id is null or matches no row,
/// so a null name beside a filled id shows a wrong id.
/// </summary>
public class SecretServiceResponse
{
    public string Id { get; set; } = null!;
    public string? Code { get; set; }

    public string? CategoryId { get; set; }
    /// <summary><c>TblCategory.NameTh</c>.</summary>
    public string? CategoryName { get; set; }

    public string ServiceTitleId { get; set; } = null!;
    /// <summary><c>TblServiceTitle.ServiceTitleText</c>.</summary>
    public string? ServiceTitleText { get; set; }

    public string? StatusId { get; set; }
    /// <summary><c>TblStatus.NameTh</c>.</summary>
    public string? StatusName { get; set; }
    /// <summary><c>TblStatus.IsType</c> (<c>OPEN</c>, <c>PENDING</c>, <c>CLOSE</c>, ...).</summary>
    public string? StatusIsType { get; set; }

    public string? OwnerId { get; set; }
    public string? OwnerName { get; set; }

    public string? ChannelIncomingId { get; set; }
    public string? ChannelIncomingName { get; set; }
    public string? ChannelOutgoingId { get; set; }
    public string? ChannelOutgoingName { get; set; }

    /// <summary><c>Call_Back</c> as stored (<c>Y</c>, <c>D</c>, ...).</summary>
    public string? CallBack { get; set; }

    public string? AccountId { get; set; }
    /// <summary>The caller's Thai name. <c>TblAccount.Id</c> has legacy duplicates; one of them is shown.</summary>
    public string? AccountName { get; set; }

    public string? Summary { get; set; }
    public string? Detail { get; set; }
    public string? ServiceArea { get; set; }

    public string? OrganizationId { get; set; }
    /// <summary><c>TblOrganization.NameTh</c>.</summary>
    public string? OrganizationName { get; set; }

    public string? ServiceReference { get; set; }
    /// <summary><c>TblReference.NameTh</c> of <c>ServiceReference</c>.</summary>
    public string? ServiceReferenceName { get; set; }
    public string? ServiceReferenceLink { get; set; }

    public string? AreaId { get; set; }
    /// <summary><c>TblArea.NameTh</c>.</summary>
    public string? AreaName { get; set; }

    public string? Remark { get; set; }

    public string? LevelSeverityId { get; set; }
    public string? LevelSeverityName { get; set; }
    public string? LevelPriorityId { get; set; }
    public string? LevelPriorityName { get; set; }
    public string? LevelSecretId { get; set; }
    public string? LevelSecretName { get; set; }

    /// <summary><c>TblService.ContactId</c> as stored (a Guid; <c>TblContact.ID</c> holds it as 32 upper-case hex
    /// digits). Written by <c>AddNewService</c> and <c>UpdateService</c>; null on services saved before. The first operation's
    /// <c>TblActivity.ContactId</c> holds the same call.</summary>
    public Guid? ContactId { get; set; }

    public string? IsEnable { get; set; }

    public DateTime? DateOpened { get; set; }
    public DateTime? DateClosed { get; set; }
    public DateTime? OnScene { get; set; }

    public string? CreatedBy { get; set; }
    public string? CreatedByName { get; set; }
    public DateTime? Created { get; set; }
    public string? UpdatedBy { get; set; }
    public string? UpdatedByName { get; set; }
    public DateTime? Updated { get; set; }
}
