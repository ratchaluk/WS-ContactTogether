using ContactTogetherApi.Data;
using Microsoft.EntityFrameworkCore;

namespace ContactTogetherApi.Helper;

/// <summary>
/// หาภูมิภาค (<c>TblRegion</c>) จากเลข 3 ตัวแรกของเบอร์โทร เทียบกับ <c>TblPhoneRegion</c> ใช้ร่วมกันระหว่าง
/// <c>AddNewAccount</c>, <c>AddNewContact</c> และ <c>GetRegionByPhoneNo</c> กติกาตรงกับ <c>RegionId</c> ของข้อมูลเดิม
/// </summary>
public sealed class RegionLookup
{
    /// <summary>
    /// <c>TblRegion.RegionName</c> ของเบอร์มือถือ <c>TblPhoneRegion</c> ไม่มีเลขนำหน้าของมือถือ จึงหาด้วยชื่อ
    /// (id สร้างโดย DB จึงอาจไม่เท่ากันในแต่ละ DB)
    /// </summary>
    private const string MobileRegionName = "มือถือ";

    /// <summary>เลขนำหน้าของ "มือถือ" ใช้เมื่อไม่มีเลขนำหน้าที่ตรงใน <c>TblPhoneRegion</c></summary>
    private static readonly string[] MobilePrefixes = ["033", "06", "08", "09"];

    /// <summary>จำนวนเลขตัวแรกของเบอร์ที่ใช้หาภูมิภาค</summary>
    private const int LeadingDigits = 3;

    private readonly Dictionary<Guid, Region> _regions;
    private readonly List<(string Prefix, Guid RegionId)> _prefixes;

    private RegionLookup(Dictionary<Guid, Region> regions, List<(string Prefix, Guid RegionId)> prefixes)
    {
        _regions = regions;
        _prefixes = prefixes;
    }

    public sealed record Region(Guid Id, string Name);

    /// <summary>โหลดภูมิภาคและเลขนำหน้าที่เปิดใช้งานทั้งหมด (ราว 30 แถว)</summary>
    public static async Task<RegionLookup> LoadAsync(ApplicationDbContext db, CancellationToken cancellationToken)
    {
        var regions = await db.TblRegions.AsNoTracking()
            .Where(r => r.IsEnable == "T")
            .Select(r => new Region(r.Id, r.RegionName))
            .ToListAsync(cancellationToken);

        var prefixes = await db.TblPhoneRegions.AsNoTracking()
            .Where(p => p.IsEnable == "T")
            .Select(p => new { p.Number, p.RegionId })
            .ToListAsync(cancellationToken);

        var regionsById = regions.ToDictionary(r => r.Id);

        return new RegionLookup(
            regionsById,
            prefixes
                .Select(p => (Prefix: p.Number.Trim(), p.RegionId))
                .Where(p => p.Prefix.Length > 0 && regionsById.ContainsKey(p.RegionId))
                // The longest prefix wins, so a 3-digit one overrides a 2-digit one it starts with.
                .OrderByDescending(p => p.Prefix.Length)
                .ToList());
    }

    /// <summary>
    /// ภูมิภาคของเบอร์จากเลข 3 ตัวแรก หรือ <c>null</c> เมื่อไม่มีเลขนำหน้าที่ตรง ไม่ตรวจความยาวของเบอร์
    /// เลขนำหน้า 2 หลักในตาราง (<c>02</c>) ตรงกับทุกเบอร์ที่ขึ้นต้นด้วยเลขนั้น
    /// </summary>
    public Region? FindByPhoneNo(string? phoneNo)
    {
        var leading = GetLeadingDigits(phoneNo);
        if (leading is null)
        {
            return null;
        }

        foreach (var (prefix, regionId) in _prefixes)
        {
            if (leading.StartsWith(prefix, StringComparison.Ordinal))
            {
                return _regions[regionId];
            }
        }

        return MobilePrefixes.Any(p => leading.StartsWith(p, StringComparison.Ordinal))
            ? _regions.Values.FirstOrDefault(r => r.Name.Trim() == MobileRegionName)
            : null;
    }

    /// <summary>
    /// ภูมิภาคที่จะบันทึก: <paramref name="regionId"/> ถ้าส่งมา ไม่งั้นหาจากเบอร์ (ได้ <c>null</c> ถ้าหาไม่พบ)
    /// คืน <c>false</c> เมื่อ <paramref name="regionId"/> ไม่ใช่ GUID หรือไม่มีภูมิภาคที่เปิดใช้งาน id นี้
    /// </summary>
    public bool TryResolve(string? regionId, string? phoneNo, out Region? region)
    {
        if (string.IsNullOrWhiteSpace(regionId))
        {
            region = FindByPhoneNo(phoneNo);
            return true;
        }

        region = null;
        return Guid.TryParse(regionId.Trim(), out var id) && _regions.TryGetValue(id, out region);
    }

    /// <summary>
    /// เลข 3 ตัวแรกของเบอร์: ตัดช่องว่าง ขีด วงเล็บ และจุด แล้วแปลง +66 / 66 เป็น 0 นำหน้า
    /// คืน <c>null</c> ถ้าไม่ได้ขึ้นต้นด้วยเลข 3 ตัวที่ตัวแรกเป็น 0 (เช่น เบอร์สั้น 1111) หรือเป็นอีเมล
    /// </summary>
    private static string? GetLeadingDigits(string? phoneNo)
    {
        if (phoneNo is null || phoneNo.Contains('@'))
        {
            return null;
        }

        var digits = string.Concat(phoneNo.Where(c => !char.IsWhiteSpace(c) && c is not ('-' or '(' or ')' or '.')));
        if (digits.StartsWith("+66", StringComparison.Ordinal))
        {
            digits = digits[3..];
            digits = digits.StartsWith('0') ? digits : "0" + digits;
        }
        else if (digits.StartsWith("66", StringComparison.Ordinal) && digits.Length is 10 or 11)
        {
            digits = "0" + digits[2..];
        }

        if (digits.Length < LeadingDigits)
        {
            return null;
        }

        var leading = digits[..LeadingDigits];
        return leading[0] == '0' && leading.All(char.IsAsciiDigit) ? leading : null;
    }
}
