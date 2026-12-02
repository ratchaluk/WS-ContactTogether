using System;
using System.Collections.Generic;

namespace ContactTogetherApi.Models;

public partial class TblSession
{
    public Guid Id { get; set; }

    public string EmployeeId { get; set; } = null!;

    public string? ServerName { get; set; }

    public DateTime SessionTime { get; set; }

    public string TokenHash { get; set; } = null!;

    public DateTime LastActiveAt { get; set; }

    public DateTime ExpiresAt { get; set; }

    public string? IpAddress { get; set; }
}
