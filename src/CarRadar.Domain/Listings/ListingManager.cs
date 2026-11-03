using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;

namespace CarRadar.Listings;

/// <summary>Upserts observed ads, keeps price history and retires ads a source no longer shows.</summary>
public class ListingManager : DomainService
{
    private readonly IRepository<Listing, Guid> _listingRepository;
    private readonly IRepository<ListingPriceHistory, Guid> _priceHistoryRepository;

    public ListingManager(
        IRepository<Listing, Guid> listingRepository,
        IRepository<ListingPriceHistory, Guid> priceHistoryRepository)
    {
        _listingRepository = listingRepository;
        _priceHistoryRepository = priceHistoryRepository;
    }

    public async Task<UpsertResult> UpsertAsync(Guid sourceId, IEnumerable<ListingSnapshot> snapshots, DateTime seenAt)
    {
        // A page can repeat an ad (featured + regular slot); the last copy wins.
        var byExternalId = new Dictionary<string, ListingSnapshot>(StringComparer.Ordinal);
        foreach (var snapshot in snapshots)
        {
            byExternalId[snapshot.EffectiveExternalId] = snapshot;
        }

        if (byExternalId.Count == 0)
        {
            return new UpsertResult(0, 0, 0, 0);
        }

        var externalIds = byExternalId.Keys.ToList();
        var existing = (await _listingRepository.GetListAsync(l => l.SourceId == sourceId && externalIds.Contains(l.ExternalId)))
            .ToDictionary(l => l.ExternalId, StringComparer.Ordinal);

        int created = 0, updated = 0, priceChanged = 0;
        var newListings = new List<Listing>();
        var history = new List<ListingPriceHistory>();

        foreach (var (externalId, snapshot) in byExternalId)
        {
            if (existing.TryGetValue(externalId, out var listing))
            {
                var change = listing.Observe(snapshot, seenAt);
                if (change.IsUpdated)
                {
                    updated++;
                }

                if (change.IsPriceChanged)
                {
                    priceChanged++;
                    history.Add(new ListingPriceHistory(GuidGenerator.Create(), listing.Id, listing.Price!.Value, seenAt));
                }
            }
            else
            {
                listing = new Listing(GuidGenerator.Create(), sourceId, snapshot, seenAt);
                newListings.Add(listing);
                created++;
                if (listing.Price.HasValue)
                {
                    history.Add(new ListingPriceHistory(GuidGenerator.Create(), listing.Id, listing.Price.Value, seenAt));
                }
            }
        }

        if (newListings.Count > 0)
        {
            await _listingRepository.InsertManyAsync(newListings);
        }

        // Existing listings are tracked by the unit of work; changes are saved with it.
        if (history.Count > 0)
        {
            await _priceHistoryRepository.InsertManyAsync(history);
        }

        return new UpsertResult(byExternalId.Count, created, updated, priceChanged);
    }

    /// <summary>
    /// Counts a miss for every active listing of the source that the run did not touch (LastSeenAt before the
    /// run started). Call it only after a run that read the whole source, or ads would be retired by mistake.
    /// </summary>
    /// <param name="listedUrlHashes">Ads the run saw listed but could not read; they are not counted as missed.</param>
    public async Task<int> MarkUnseenAsync(
        Guid sourceId,
        DateTime runStartedAt,
        int missedRunsBeforeRemoved,
        DateTime now,
        IReadOnlyCollection<string>? listedUrlHashes = null)
    {
        var unseen = await _listingRepository.GetListAsync(l =>
            l.SourceId == sourceId && l.Status == ListingStatus.Active && l.LastSeenAt < runStartedAt);

        if (listedUrlHashes is { Count: > 0 })
        {
            var listed = listedUrlHashes as ISet<string> ?? new HashSet<string>(listedUrlHashes, StringComparer.Ordinal);
            unseen = unseen.Where(l => !listed.Contains(l.UrlHash)).ToList();
        }

        var removed = 0;
        foreach (var listing in unseen)
        {
            if (listing.MarkMissed(missedRunsBeforeRemoved, now))
            {
                removed++;
            }
        }

        await _listingRepository.UpdateManyAsync(unseen);
        return removed;
    }

    /// <summary>Adds an ad the user pasted by hand (Facebook and the like). The same link cannot be added twice.</summary>
    public async Task<Listing> CreateManualAsync(Guid manualSourceId, ListingSnapshot snapshot, DateTime now)
    {
        if (await _listingRepository.AnyAsync(l => l.UrlHash == snapshot.UrlHash))
        {
            throw new BusinessException(CarRadarDomainErrorCodes.DuplicateListingUrl);
        }

        var listing = new Listing(GuidGenerator.Create(), manualSourceId, snapshot, now);
        await _listingRepository.InsertAsync(listing);
        if (listing.Price.HasValue)
        {
            await _priceHistoryRepository.InsertAsync(new ListingPriceHistory(GuidGenerator.Create(), listing.Id, listing.Price.Value, now));
        }

        return listing;
    }
}

public readonly record struct UpsertResult(int Found, int New, int Updated, int PriceChanged);
