using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;

namespace CarRadar.Listings;

public interface IListingAppService : IApplicationService
{
    Task<PagedResultDto<ListingDto>> GetListAsync(GetListingsInput input);

    Task<ListingDetailDto> GetAsync(Guid id);

    /// <summary>Every price the ad has had, oldest first.</summary>
    Task<List<PriceHistoryPointDto>> GetPriceHistoryAsync(Guid id);

    /// <summary>Saves an ad pasted by hand, with Source = Manual. The same link cannot be added twice.</summary>
    Task<ListingDetailDto> CreateManualAsync(CreateManualListingDto input);

    Task MarkFavoriteAsync(Guid id, bool isFavorite);

    /// <summary>A private note; only its author sees it.</summary>
    Task<ListingNoteDto> AddNoteAsync(Guid id, AddListingNoteDto input);

    Task DeleteNoteAsync(Guid id, Guid noteId);
}
