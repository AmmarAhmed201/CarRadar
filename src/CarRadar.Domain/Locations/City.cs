using Volo.Abp;
using Volo.Abp.Domain.Entities;

namespace CarRadar.Locations;

public class City : Entity<int>
{
    public int GovernorateId { get; private set; }
    public string NameEn { get; private set; } = default!;
    public string NameAr { get; private set; } = default!;

    protected City()
    {
    }

    public City(int governorateId, string nameEn, string nameAr)
    {
        GovernorateId = governorateId;
        NameEn = Check.NotNullOrWhiteSpace(nameEn, nameof(nameEn), LocationConsts.MaxNameLength);
        NameAr = Check.NotNullOrWhiteSpace(nameAr, nameof(nameAr), LocationConsts.MaxNameLength);
    }
}
