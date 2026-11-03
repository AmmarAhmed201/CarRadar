using System;
using Volo.Abp.Domain.Entities;

namespace CarRadar.Listings;

/// <summary>A price we observed. A row is written on first sight and then only when the price changes.</summary>
public class ListingPriceHistory : Entity<Guid>
{
    public Guid ListingId { get; private set; }
    public decimal Price { get; private set; }
    public DateTime ObservedAt { get; private set; }

    protected ListingPriceHistory()
    {
    }

    public ListingPriceHistory(Guid id, Guid listingId, decimal price, DateTime observedAt)
        : base(id)
    {
        ListingId = listingId;
        Price = price;
        ObservedAt = observedAt;
    }
}
