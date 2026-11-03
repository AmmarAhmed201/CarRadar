using Volo.Abp;
using Volo.Abp.Domain.Entities;

namespace CarRadar.Locations;

public class Governorate : Entity<int>
{
    /// <summary>Stable code used by the seeder, e.g. CAI, GIZ, ALX.</summary>
    public string Code { get; private set; } = default!;
    public string NameEn { get; private set; } = default!;
    public string NameAr { get; private set; } = default!;
    public int SortOrder { get; private set; }

    protected Governorate()
    {
    }

    public Governorate(string code, string nameEn, string nameAr, int sortOrder)
    {
        Code = Check.NotNullOrWhiteSpace(code, nameof(code), LocationConsts.MaxCodeLength);
        NameEn = Check.NotNullOrWhiteSpace(nameEn, nameof(nameEn), LocationConsts.MaxNameLength);
        NameAr = Check.NotNullOrWhiteSpace(nameAr, nameof(nameAr), LocationConsts.MaxNameLength);
        SortOrder = sortOrder;
    }
}
