using System.ComponentModel;

public class ServiceRequestReportDateTimeRequest
{
    // ISO 8601 เวลาไทย ไม่มี offset เช่น "2026-07-01T08:00:00" (วินาทีไม่บังคับ)
    [DefaultValue("2026-07-01T00:00:00")]
    public string? P_Start { get; set; }

    [DefaultValue("2026-07-31T23:59:59")]
    public string? P_Finish { get; set; }
}

public class ServiceRequestReportRequestMainOrganization : ServiceRequestReportDateTimePagedRequest
{
    // TblOrganization.Id ของหน่วยงานหลัก ได้ SR ของหน่วยงานหลักและทุกหน่วยงานย่อยใต้มัน
    [DefaultValue("00E071487E1343B987C548DEDAE71113")]
    public string? P_MainOrg { get; set; }
    [DefaultValue("00E071487E1343B987C548DEDAE71267")]
    public string? P_SubOrg { get; set; }
}

public class ServiceRequestReportDateTimePagedRequest : ServiceRequestReportDateTimeRequest
{
    // แบ่งหน้า: หน้าเริ่มที่ 1
    [DefaultValue(1)]
    public int PageNumber { get; set; } = 1;

    // จำนวนรายการต่อหน้า
    [DefaultValue(20)]
    public int PageSize { get; set; } = 20;
}

public class ServiceRequestReportRequestService : ServiceRequestReportDateTimeRequest
{
    // TblCategory.Id ของประเภทบริการระดับบนสุด (Q&A, Claim, Literature, Contact Info, …) เทียบกับ TblService.CategoryId
    [DefaultValue("0168B738100C4CBAB9AA45906AD4D8E5")]
    public string? P_Service { get; set; }

    // แบ่งหน้า: หน้าเริ่มที่ 1
    [DefaultValue(1)]
    public int PageNumber { get; set; } = 1;

    // จำนวนรายการต่อหน้า
    [DefaultValue(20)]
    public int PageSize { get; set; } = 20;
}

public class ServiceRequestReportRequestServiceTitle : ServiceRequestReportDateTimeRequest
{
    // TblCategory.Id ของประเภทบริการระดับบนสุด (Q&A, Claim, Literature, Contact Info, …) เทียบกับ TblService.CategoryId
    [DefaultValue("345AAC1D-96E2-F111-8E93-96F1F7A12F5E")]
    public string? P_ServiceTitle { get; set; }

    // แบ่งหน้า: หน้าเริ่มที่ 1
    [DefaultValue(1)]
    public int PageNumber { get; set; } = 1;

    // จำนวนรายการต่อหน้า
    [DefaultValue(20)]
    public int PageSize { get; set; } = 20;
}