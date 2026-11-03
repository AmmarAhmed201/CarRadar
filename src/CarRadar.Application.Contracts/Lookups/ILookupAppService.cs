using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;

namespace CarRadar.Lookups;

/// <summary>Governorates, cities, makes and models for filters and the add-by-link form.</summary>
public interface ILookupAppService : IApplicationService
{
    Task<List<GovernorateDto>> GetGovernoratesAsync();

    Task<List<MakeDto>> GetMakesAsync();
}

public class GovernorateDto
{
    public int Id { get; set; }
    public string Code { get; set; } = default!;
    public string NameEn { get; set; } = default!;
    public string NameAr { get; set; } = default!;
    public List<CityDto> Cities { get; set; } = new();
}

public class CityDto
{
    public int Id { get; set; }
    public string NameEn { get; set; } = default!;
    public string NameAr { get; set; } = default!;
}

public class MakeDto
{
    public int Id { get; set; }
    public string NameEn { get; set; } = default!;
    public string NameAr { get; set; } = default!;
    public List<ModelDto> Models { get; set; } = new();
}

public class ModelDto
{
    public int Id { get; set; }
    public string NameEn { get; set; } = default!;
    public string NameAr { get; set; } = default!;
}
