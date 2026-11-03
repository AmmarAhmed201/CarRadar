using Volo.Abp;
using Volo.Abp.Domain.Entities;
using CarRadar.Normalization;

namespace CarRadar.Vehicles;

/// <summary>
/// Maps a spelling ("هيونداي", "النترا", "Elantra") to a make, and to a model when <see cref="ModelId"/> is set.
/// The same model alias can exist under several makes (Lanos: Chevrolet and Daewoo); it is then used only with a known make.
/// </summary>
public class VehicleAlias : Entity<int>
{
    public string Alias { get; private set; } = default!;
    public int MakeId { get; private set; }
    public int? ModelId { get; private set; }

    /// <summary>
    /// False for spellings that are also everyday words ("City", "سول", "كروز" as in cruise control, "جيب" for any SUV).
    /// They are matched against the make/model fields only, never against the free title.
    /// </summary>
    public bool TitleSafe { get; private set; }

    protected VehicleAlias()
    {
    }

    public VehicleAlias(string alias, int makeId, int? modelId, bool titleSafe = true)
    {
        Alias = Check.NotNullOrWhiteSpace(ArabicText.Fold(alias), nameof(alias), VehicleConsts.MaxAliasLength);
        MakeId = makeId;
        ModelId = modelId;
        TitleSafe = titleSafe;
    }
}
