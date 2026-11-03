using Volo.Abp;
using Volo.Abp.Domain.Entities;

namespace CarRadar.Vehicles;

public class CarModel : Entity<int>
{
    public int MakeId { get; private set; }
    public string NameEn { get; private set; } = default!;
    public string NameAr { get; private set; } = default!;

    protected CarModel()
    {
    }

    public CarModel(int makeId, string nameEn, string nameAr)
    {
        MakeId = makeId;
        NameEn = Check.NotNullOrWhiteSpace(nameEn, nameof(nameEn), VehicleConsts.MaxNameLength);
        NameAr = Check.NotNullOrWhiteSpace(nameAr, nameof(nameAr), VehicleConsts.MaxNameLength);
    }
}
