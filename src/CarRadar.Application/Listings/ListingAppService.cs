using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CarRadar.Locations;
using CarRadar.Normalization;
using CarRadar.Permissions;
using CarRadar.Sources;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Users;

namespace CarRadar.Listings;

[Authorize(CarRadarPermissions.Listings.Default)]
public class ListingAppService : CarRadarAppService, IListingAppService
{
    private readonly IRepository<Listing, Guid> _listingRepository;
    private readonly IRepository<ListingPriceHistory, Guid> _historyRepository;
    private readonly IRepository<ListingFavorite, Guid> _favoriteRepository;
    private readonly IRepository<ListingNote, Guid> _noteRepository;
    private readonly IRepository<Source, Guid> _sourceRepository;
    private readonly IRepository<City, int> _cityRepository;
    private readonly IRepository<Governorate, int> _governorateRepository;
    private readonly ListingManager _listingManager;
    private readonly ILookupIndexProvider _lookups;

    public ListingAppService(
        IRepository<Listing, Guid> listingRepository,
        IRepository<ListingPriceHistory, Guid> historyRepository,
        IRepository<ListingFavorite, Guid> favoriteRepository,
        IRepository<ListingNote, Guid> noteRepository,
        IRepository<Source, Guid> sourceRepository,
        IRepository<City, int> cityRepository,
        IRepository<Governorate, int> governorateRepository,
        ListingManager listingManager,
        ILookupIndexProvider lookups)
    {
        _listingRepository = listingRepository;
        _historyRepository = historyRepository;
        _favoriteRepository = favoriteRepository;
        _noteRepository = noteRepository;
        _sourceRepository = sourceRepository;
        _cityRepository = cityRepository;
        _governorateRepository = governorateRepository;
        _listingManager = listingManager;
        _lookups = lookups;
    }

    public async Task<PagedResultDto<ListingDto>> GetListAsync(GetListingsInput input)
    {
        var query = await FilterAsync(input);
        var total = await AsyncExecuter.LongCountAsync(query);
        var listings = await AsyncExecuter.ToListAsync(Sort(query, input.Sorting)
            .Skip(input.SkipCount)
            .Take(input.MaxResultCount));

        var favorites = await FavoriteIdsAsync(listings.Select(l => l.Id).ToList());
        var sourceNames = await SourceNamesAsync();

        var items = listings.Select(l =>
        {
            var dto = ObjectMapper.Map<Listing, ListingDto>(l);
            dto.SourceName = sourceNames.GetValueOrDefault(l.SourceId);
            dto.IsFavorite = favorites.Contains(l.Id);
            return dto;
        }).ToList();

        return new PagedResultDto<ListingDto>(total, items);
    }

    public async Task<ListingDetailDto> GetAsync(Guid id)
    {
        var listing = await _listingRepository.GetAsync(id);
        return await ToDetailAsync(listing);
    }

    public async Task<List<PriceHistoryPointDto>> GetPriceHistoryAsync(Guid id)
    {
        if (!await _listingRepository.AnyAsync(l => l.Id == id))
        {
            throw new EntityNotFoundException(typeof(Listing), id);
        }

        var history = await _historyRepository.GetListAsync(h => h.ListingId == id);
        return history
            .OrderBy(h => h.ObservedAt)
            .Select(h => new PriceHistoryPointDto { Price = h.Price, ObservedAt = h.ObservedAt })
            .ToList();
    }

    [Authorize(CarRadarPermissions.Listings.CreateManual)]
    public async Task<ListingDetailDto> CreateManualAsync(CreateManualListingDto input)
    {
        var url = input.SourceUrl.Trim();
        var canonical = Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https"
            ? UrlNormalizer.Normalize(url)
            : null;
        if (canonical == null)
        {
            throw new BusinessException(CarRadarDomainErrorCodes.InvalidListingUrl).WithData("Url", url);
        }

        // Make and model become the canonical spelling when we know them; otherwise they stay as typed.
        var vehicle = (await _lookups.GetVehicleIndexAsync()).Match(input.Make, input.Model, null);
        var (governorate, city) = await ResolveLocationAsync(input.GovernorateId, input.CityId);

        var snapshot = new ListingSnapshot
        {
            SourceUrl = url,
            UrlHash = UrlNormalizer.Hash(canonical),
            Title = Clean(input.Title),
            Make = vehicle?.Make ?? Clean(input.Make),
            Model = vehicle?.Model ?? Clean(input.Model),
            Year = input.Year,
            Kilometers = input.Kilometers,
            Transmission = input.Transmission,
            FuelType = input.FuelType,
            Price = input.Price,
            IsNegotiable = input.IsNegotiable,
            GovernorateId = governorate?.Id,
            Governorate = governorate?.NameEn,
            CityId = city?.Id,
            City = city?.NameEn
        };

        var manualSource = await _sourceRepository.GetAsync(s => s.Name == SourceNames.Manual);
        var listing = await _listingManager.CreateManualAsync(manualSource.Id, snapshot, Clock.Now);

        if (!string.IsNullOrWhiteSpace(input.Note))
        {
            await _noteRepository.InsertAsync(new ListingNote(GuidGenerator.Create(), listing.Id, input.Note));
        }

        await CurrentUnitOfWork!.SaveChangesAsync();
        return await ToDetailAsync(listing);
    }

    public async Task MarkFavoriteAsync(Guid id, bool isFavorite)
    {
        var userId = CurrentUser.GetId();
        var existing = await _favoriteRepository.FirstOrDefaultAsync(f => f.ListingId == id && f.UserId == userId);

        if (isFavorite && existing == null)
        {
            if (!await _listingRepository.AnyAsync(l => l.Id == id))
            {
                throw new EntityNotFoundException(typeof(Listing), id);
            }

            await _favoriteRepository.InsertAsync(new ListingFavorite(GuidGenerator.Create(), id, userId));
        }
        else if (!isFavorite && existing != null)
        {
            await _favoriteRepository.DeleteAsync(existing);
        }
    }

    public async Task<ListingNoteDto> AddNoteAsync(Guid id, AddListingNoteDto input)
    {
        if (!await _listingRepository.AnyAsync(l => l.Id == id))
        {
            throw new EntityNotFoundException(typeof(Listing), id);
        }

        var note = await _noteRepository.InsertAsync(new ListingNote(GuidGenerator.Create(), id, input.Text), autoSave: true);
        return ObjectMapper.Map<ListingNote, ListingNoteDto>(note);
    }

    public async Task DeleteNoteAsync(Guid id, Guid noteId)
    {
        var userId = CurrentUser.GetId();
        var note = await _noteRepository.FirstOrDefaultAsync(n => n.Id == noteId && n.ListingId == id && n.CreatorId == userId)
                   ?? throw new EntityNotFoundException(typeof(ListingNote), noteId);
        await _noteRepository.DeleteAsync(note);
    }

    private async Task<IQueryable<Listing>> FilterAsync(GetListingsInput input)
    {
        var query = await _listingRepository.GetQueryableAsync();

        if (!string.IsNullOrWhiteSpace(input.Search))
        {
            foreach (var word in input.Search.Trim().ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(5))
            {
                query = query.Where(l =>
                    (l.Title != null && l.Title.ToLower().Contains(word)) ||
                    (l.Make != null && l.Make.ToLower().Contains(word)) ||
                    (l.Model != null && l.Model.ToLower().Contains(word)));
            }
        }

        var governorateIds = input.GovernorateIds?.Distinct().ToList();
        var sourceIds = input.SourceIds?.Distinct().ToList();

        query = query
            .WhereIf(input.Status.HasValue, l => l.Status == input.Status)
            .WhereIf(!string.IsNullOrWhiteSpace(input.Make), l => l.Make == input.Make)
            .WhereIf(!string.IsNullOrWhiteSpace(input.Model), l => l.Model == input.Model)
            .WhereIf(input.YearMin.HasValue, l => l.Year >= input.YearMin)
            .WhereIf(input.YearMax.HasValue, l => l.Year <= input.YearMax)
            .WhereIf(input.PriceMin.HasValue, l => l.Price >= input.PriceMin)
            .WhereIf(input.PriceMax.HasValue, l => l.Price <= input.PriceMax)
            .WhereIf(input.KilometersMax.HasValue, l => l.Kilometers <= input.KilometersMax)
            .WhereIf(governorateIds is { Count: > 0 }, l => l.GovernorateId != null && governorateIds!.Contains(l.GovernorateId.Value))
            .WhereIf(input.CityId.HasValue, l => l.CityId == input.CityId)
            .WhereIf(input.Transmission.HasValue, l => l.Transmission == input.Transmission)
            .WhereIf(input.FuelType.HasValue, l => l.FuelType == input.FuelType)
            .WhereIf(input.SellerType.HasValue, l => l.SellerType == input.SellerType)
            .WhereIf(sourceIds is { Count: > 0 }, l => sourceIds!.Contains(l.SourceId))
            .WhereIf(input.PriceDroppedOnly, l => l.PreviousPrice != null && l.Price < l.PreviousPrice);

        if (input.NewWithinDays.HasValue)
        {
            var since = Clock.Now.AddDays(-input.NewWithinDays.Value);
            query = query.Where(l => l.FirstSeenAt >= since);
        }

        if (input.FavoritesOnly)
        {
            var userId = CurrentUser.GetId();
            var favorites = (await _favoriteRepository.GetQueryableAsync()).Where(f => f.UserId == userId).Select(f => f.ListingId);
            query = query.Where(l => favorites.Contains(l.Id));
        }

        return query;
    }

    /// <summary>Unknown values (null price, km, year) always sort last; they are never treated as zero.</summary>
    private static IQueryable<Listing> Sort(IQueryable<Listing> query, string? sorting)
    {
        IOrderedQueryable<Listing> ordered = sorting switch
        {
            ListingSorting.PriceAsc => query.OrderBy(l => l.Price == null).ThenBy(l => l.Price),
            ListingSorting.PriceDesc => query.OrderBy(l => l.Price == null).ThenByDescending(l => l.Price),
            ListingSorting.KilometersAsc => query.OrderBy(l => l.Kilometers == null).ThenBy(l => l.Kilometers),
            ListingSorting.YearDesc => query.OrderBy(l => l.Year == null).ThenByDescending(l => l.Year),
            ListingSorting.PriceDropped => query.OrderBy(l => l.PriceChangedAt == null).ThenByDescending(l => l.PriceChangedAt),
            _ => query.OrderByDescending(l => l.FirstSeenAt)
        };

        return ordered.ThenBy(l => l.Id);
    }

    private async Task<(Governorate? Governorate, City? City)> ResolveLocationAsync(int? governorateId, int? cityId)
    {
        City? city = null;
        if (cityId.HasValue)
        {
            city = await _cityRepository.GetAsync(cityId.Value);
            if (governorateId.HasValue && governorateId != city.GovernorateId)
            {
                throw new UserFriendlyException(L["CityNotInGovernorate"]);
            }

            governorateId = city.GovernorateId;
        }

        var governorate = governorateId.HasValue ? await _governorateRepository.GetAsync(governorateId.Value) : null;
        return (governorate, city);
    }

    private async Task<ListingDetailDto> ToDetailAsync(Listing listing)
    {
        var dto = ObjectMapper.Map<Listing, ListingDetailDto>(listing);
        dto.SourceName = (await SourceNamesAsync()).GetValueOrDefault(listing.SourceId);
        dto.IsFavorite = (await FavoriteIdsAsync(new List<Guid> { listing.Id })).Count > 0;

        if (CurrentUser.Id.HasValue)
        {
            var userId = CurrentUser.Id.Value;
            var notes = await _noteRepository.GetListAsync(n => n.ListingId == listing.Id && n.CreatorId == userId);
            dto.Notes = notes.OrderByDescending(n => n.CreationTime)
                .Select(n => ObjectMapper.Map<ListingNote, ListingNoteDto>(n))
                .ToList();
        }

        return dto;
    }

    private async Task<HashSet<Guid>> FavoriteIdsAsync(List<Guid> listingIds)
    {
        if (!CurrentUser.Id.HasValue || listingIds.Count == 0)
        {
            return new HashSet<Guid>();
        }

        var userId = CurrentUser.Id.Value;
        var favorites = await _favoriteRepository.GetListAsync(f => f.UserId == userId && listingIds.Contains(f.ListingId));
        return favorites.Select(f => f.ListingId).ToHashSet();
    }

    private async Task<Dictionary<Guid, string>> SourceNamesAsync() =>
        (await _sourceRepository.GetListAsync()).ToDictionary(s => s.Id, s => s.Name);

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
