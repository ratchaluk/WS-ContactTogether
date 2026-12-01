using System;
using System.Collections.Generic;

namespace ContactTogetherApi.Models;

public partial class TblPhoneRegion
{
    public Guid Id { get; set; }

    public Guid RegionId { get; set; }

    public string Number { get; set; } = null!;

    public string IsEnable { get; set; } = null!;

    public DateTime Created { get; set; }

    public string? CreatedBy { get; set; }
}
