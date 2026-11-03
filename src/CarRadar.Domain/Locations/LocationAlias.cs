using Volo.Abp;
using Volo.Abp.Domain.Entities;
using CarRadar.Normalization;

namespace CarRadar.Locations;

/// <summary>Maps free text such as "التجمع" or "6 October" to a governorate and, when known, a city.</summary>
public class LocationAlias : Entity<int>
{
    /// <summary>Folded with <see cref="ArabicText.Fold"/>, so lookups ignore hamza forms, taa marbuta, digit script and case.</summary>
    public string Alias { get; private set; } = default!;
    public int GovernorateId { get; private set; }
    public int? CityId { get; private set; }

    protected LocationAlias()
    {
    }

    public LocationAlias(string alias, int governorateId, int? cityId)
    {
        Alias = Check.NotNullOrWhiteSpace(ArabicText.Fold(alias), nameof(alias), LocationConsts.MaxAliasLength);
        GovernorateId = governorateId;
        CityId = cityId;
    }
}
