using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using Volo.Abp.Application.Dtos;

namespace CarRadar.Listings;

public class ListingDto : EntityDto<Guid>
{
    public Guid SourceId { get; set; }
    public string? SourceName { get; set; }

    /// <summary>The original ad. The UI always opens it in a new tab.</summary>
    public string SourceUrl { get; set; } = default!;

    public string? Title { get; set; }
    public string? Make { get; set; }
    public string? Model { get; set; }
    public string? Trim { get; set; }
    public int? Year { get; set; }
    public int? Kilometers { get; set; }
    public TransmissionType? Transmission { get; set; }
    public FuelType? FuelType { get; set; }
    public decimal? Price { get; set; }
    public bool IsNegotiable { get; set; }
    public decimal? PreviousPrice { get; set; }
    public DateTime? PriceChangedAt { get; set; }
    public int? GovernorateId { get; set; }
    public string? Governorate { get; set; }
    public int? CityId { get; set; }
    public string? City { get; set; }
    public SellerType? SellerType { get; set; }
    public string? ImageUrl { get; set; }
    public DateTime FirstSeenAt { get; set; }
    public DateTime LastSeenAt { get; set; }
    public ListingStatus Status { get; set; }

    /// <summary>What the source showed when a value could not be parsed ("٤٥٠ ألف قابل للتفاوض").</summary>
    public string? PriceText { get; set; }
    public string? KilometersText { get; set; }
    public string? YearText { get; set; }
    public string? LocationText { get; set; }

    public bool IsFavorite { get; set; }
}

public class ListingDetailDto : ListingDto
{
    public string? BodyType { get; set; }
    public string? Color { get; set; }
    public DateTime? RemovedAt { get; set; }
    public string? RawJson { get; set; }
    public List<ListingNoteDto> Notes { get; set; } = new();
}

public class ListingNoteDto : EntityDto<Guid>
{
    public string Text { get; set; } = default!;
    public DateTime CreationTime { get; set; }
}

public class PriceHistoryPointDto
{
    public decimal Price { get; set; }
    public DateTime ObservedAt { get; set; }
}

public static class ListingSorting
{
    public const string Newest = "newest";
    public const string PriceAsc = "price";
    public const string PriceDesc = "-price";
    public const string KilometersAsc = "km";
    public const string YearDesc = "-year";
    public const string PriceDropped = "dropped";

    public static readonly string[] All = { Newest, PriceAsc, PriceDesc, KilometersAsc, YearDesc, PriceDropped };
}

public class GetListingsInput : PagedResultRequestDto
{
    /// <summary>Words in the title, make or model.</summary>
    [StringLength(128)]
    public string? Search { get; set; }

    public string? Make { get; set; }
    public string? Model { get; set; }
    public int? YearMin { get; set; }
    public int? YearMax { get; set; }
    public decimal? PriceMin { get; set; }
    public decimal? PriceMax { get; set; }
    public int? KilometersMax { get; set; }
    public List<int>? GovernorateIds { get; set; }
    public int? CityId { get; set; }
    public TransmissionType? Transmission { get; set; }
    public FuelType? FuelType { get; set; }
    public SellerType? SellerType { get; set; }
    public List<Guid>? SourceIds { get; set; }

    /// <summary>Defaults to Active. Pass Removed/Sold to see ads that left the source.</summary>
    public ListingStatus? Status { get; set; } = ListingStatus.Active;

    /// <summary>Only ads whose latest price change was a drop.</summary>
    public bool PriceDroppedOnly { get; set; }

    public bool FavoritesOnly { get; set; }

    /// <summary>Only ads first seen in the last N days.</summary>
    [Range(1, 365)]
    public int? NewWithinDays { get; set; }

    /// <summary>One of <see cref="ListingSorting.All"/>; newest first by default.</summary>
    public string? Sorting { get; set; }
}

public class CreateManualListingDto
{
    /// <summary>Any ad link: Facebook Marketplace, a group post, or another site.</summary>
    [Required]
    [StringLength(ListingConsts.MaxSourceUrlLength)]
    public string SourceUrl { get; set; } = default!;

    [StringLength(ListingConsts.MaxTitleLength)]
    public string? Title { get; set; }

    [Range(1, 1_000_000_000)]
    public decimal? Price { get; set; }

    public bool IsNegotiable { get; set; }

    [StringLength(ListingConsts.MaxMakeLength)]
    public string? Make { get; set; }

    [StringLength(ListingConsts.MaxModelLength)]
    public string? Model { get; set; }

    [Range(ListingConsts.MinYear, 2100)]
    public int? Year { get; set; }

    [Range(0, 2_000_000)]
    public int? Kilometers { get; set; }

    public TransmissionType? Transmission { get; set; }
    public FuelType? FuelType { get; set; }
    public int? GovernorateId { get; set; }
    public int? CityId { get; set; }

    /// <summary>Optional first note, e.g. who the seller is.</summary>
    [StringLength(ListingConsts.MaxNoteLength)]
    public string? Note { get; set; }
}

public class AddListingNoteDto
{
    [Required]
    [StringLength(ListingConsts.MaxNoteLength)]
    public string Text { get; set; } = default!;
}
