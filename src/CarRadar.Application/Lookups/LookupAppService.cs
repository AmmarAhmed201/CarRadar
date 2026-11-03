using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CarRadar.Locations;
using CarRadar.Permissions;
using CarRadar.Vehicles;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp.Domain.Repositories;

namespace CarRadar.Lookups;

[Authorize(CarRadarPermissions.Listings.Default)]
public class LookupAppService : CarRadarAppService, ILookupAppService
{
    private readonly IRepository<Governorate, int> _governorateRepository;
    private readonly IRepository<City, int> _cityRepository;
    private readonly IRepository<CarMake, int> _makeRepository;
    private readonly IRepository<CarModel, int> _modelRepository;

    public LookupAppService(
        IRepository<Governorate, int> governorateRepository,
        IRepository<City, int> cityRepository,
        IRepository<CarMake, int> makeRepository,
        IRepository<CarModel, int> modelRepository)
    {
        _governorateRepository = governorateRepository;
        _cityRepository = cityRepository;
        _makeRepository = makeRepository;
        _modelRepository = modelRepository;
    }

    public async Task<List<GovernorateDto>> GetGovernoratesAsync()
    {
        var cities = (await _cityRepository.GetListAsync()).ToLookup(c => c.GovernorateId);
        return (await _governorateRepository.GetListAsync())
            .OrderBy(g => g.SortOrder)
            .Select(g => new GovernorateDto
            {
                Id = g.Id,
                Code = g.Code,
                NameEn = g.NameEn,
                NameAr = g.NameAr,
                Cities = cities[g.Id]
                    .OrderBy(c => c.NameEn)
                    .Select(c => new CityDto { Id = c.Id, NameEn = c.NameEn, NameAr = c.NameAr })
                    .ToList()
            })
            .ToList();
    }

    public async Task<List<MakeDto>> GetMakesAsync()
    {
        var models = (await _modelRepository.GetListAsync()).ToLookup(m => m.MakeId);
        return (await _makeRepository.GetListAsync())
            .OrderBy(m => m.NameEn)
            .Select(m => new MakeDto
            {
                Id = m.Id,
                NameEn = m.NameEn,
                NameAr = m.NameAr,
                Models = models[m.Id]
                    .OrderBy(x => x.NameEn)
                    .Select(x => new ModelDto { Id = x.Id, NameEn = x.NameEn, NameAr = x.NameAr })
                    .ToList()
            })
            .ToList();
    }
}
