using Volo.Abp;
using Volo.Abp.Domain.Entities;

namespace CarRadar.Vehicles;

public class CarMake : Entity<int>
{
    public string NameEn { get; private set; } = default!;
    public string NameAr { get; private set; } = default!;

    protected CarMake()
    {
    }

    public CarMake(string nameEn, string nameAr)
    {
        NameEn = Check.NotNullOrWhiteSpace(nameEn, nameof(nameEn), VehicleConsts.MaxNameLength);
        NameAr = Check.NotNullOrWhiteSpace(nameAr, nameof(nameAr), VehicleConsts.MaxNameLength);
    }
}
