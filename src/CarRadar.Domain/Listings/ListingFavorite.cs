using System;
using Volo.Abp.Domain.Entities.Auditing;

namespace CarRadar.Listings;

/// <summary>A user's star on a listing. One row per (ListingId, UserId).</summary>
public class ListingFavorite : CreationAuditedEntity<Guid>
{
    public Guid ListingId { get; private set; }
    public Guid UserId { get; private set; }

    protected ListingFavorite()
    {
    }

    public ListingFavorite(Guid id, Guid listingId, Guid userId)
        : base(id)
    {
        ListingId = listingId;
        UserId = userId;
    }
}
