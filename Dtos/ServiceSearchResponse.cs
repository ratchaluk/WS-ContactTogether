namespace ContactTogetherApi.Dtos;

/// <summary>One row of a <c>GET /Services/SearchService</c> result. Names are the Thai ones.</summary>
public class ServiceSearchResponse
{
    public string? ServiceId { get; set; }

    public string? ServiceCode { get; set; }

    /// <summary>The owning employee's full name.</summary>
    public string? ServiceOwner { get; set; }

    /// <summary><c>TblAccount.Id</c> ของผู้ติดต่อในเรื่องนี้ (ตัวพิมพ์ใหญ่) ใช้แยกว่าแถวไหนเป็นของใครเมื่อค้นด้วยเบอร์</summary>
    public string? AccountId { get; set; }

    public string? AccountFullname { get; set; }

    /// <summary><c>TblService.ContactId</c> ในรูปแบบ <c>TblContact.Id</c> <c>null</c> สำหรับเรื่องเก่า</summary>
    public string? ContactId { get; set; }

    /// <summary>The <c>TblCategory</c> name.</summary>
    public string? ServiceType { get; set; }

    /// <summary><c>TblServiceTitles.Id</c> (หัวข้อเรื่อง) ตัวพิมพ์ใหญ่</summary>
    public string? ServiceTitleId { get; set; }

    public string? ServiceSummary { get; set; }

    /// <summary>The <c>TblStatus</c> name.</summary>
    public string? ServicesStatus { get; set; }

    /// <summary><c>TblService.Created</c>, Thai local time without an offset.</summary>
    public DateTime? ServiceCreated { get; set; }
}
