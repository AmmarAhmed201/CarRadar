using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;

namespace CarRadar.Listings;

/// <summary>A user's private note on a listing ("called the seller, wants 430k").</summary>
public class ListingNote : CreationAuditedEntity<Guid>
{
    public Guid ListingId { get; private set; }
    public string Text { get; private set; } = default!;

    protected ListingNote()
    {
    }

    public ListingNote(Guid id, Guid listingId, string text)
        : base(id)
    {
        ListingId = listingId;
        Text = Check.NotNullOrWhiteSpace(text, nameof(text), ListingConsts.MaxNoteLength).Trim();
    }
}
