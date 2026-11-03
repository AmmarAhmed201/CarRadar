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
