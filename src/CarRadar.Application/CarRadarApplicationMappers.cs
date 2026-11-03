using CarRadar.Listings;
using CarRadar.ScrapeRuns;
using CarRadar.Sources;
using Riok.Mapperly.Abstractions;
using Volo.Abp.Mapperly;

namespace CarRadar;

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class SourceToSourceDtoMapper : MapperBase<Source, SourceDto>
{
    [MapperIgnoreTarget(nameof(SourceDto.AdapterEnabled))]
    public override partial SourceDto Map(Source source);

    [MapperIgnoreTarget(nameof(SourceDto.AdapterEnabled))]
    public override partial void Map(Source source, SourceDto destination);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class ScrapeRunToScrapeRunDtoMapper : MapperBase<ScrapeRun, ScrapeRunDto>
{
    [MapperIgnoreTarget(nameof(ScrapeRunDto.SourceName))]
    public override partial ScrapeRunDto Map(ScrapeRun source);

    [MapperIgnoreTarget(nameof(ScrapeRunDto.SourceName))]
    public override partial void Map(ScrapeRun source, ScrapeRunDto destination);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class ListingToListingDtoMapper : MapperBase<Listing, ListingDto>
{
    [MapperIgnoreTarget(nameof(ListingDto.SourceName))]
    [MapperIgnoreTarget(nameof(ListingDto.IsFavorite))]
    public override partial ListingDto Map(Listing source);

    [MapperIgnoreTarget(nameof(ListingDto.SourceName))]
    [MapperIgnoreTarget(nameof(ListingDto.IsFavorite))]
    public override partial void Map(Listing source, ListingDto destination);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class ListingToListingDetailDtoMapper : MapperBase<Listing, ListingDetailDto>
{
    [MapperIgnoreTarget(nameof(ListingDetailDto.SourceName))]
    [MapperIgnoreTarget(nameof(ListingDetailDto.IsFavorite))]
    [MapperIgnoreTarget(nameof(ListingDetailDto.Notes))]
    public override partial ListingDetailDto Map(Listing source);

    [MapperIgnoreTarget(nameof(ListingDetailDto.SourceName))]
    [MapperIgnoreTarget(nameof(ListingDetailDto.IsFavorite))]
    [MapperIgnoreTarget(nameof(ListingDetailDto.Notes))]
    public override partial void Map(Listing source, ListingDetailDto destination);
}

[Mapper(RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public partial class ListingNoteToListingNoteDtoMapper : MapperBase<ListingNote, ListingNoteDto>
{
    public override partial ListingNoteDto Map(ListingNote source);

    public override partial void Map(ListingNote source, ListingNoteDto destination);
}
