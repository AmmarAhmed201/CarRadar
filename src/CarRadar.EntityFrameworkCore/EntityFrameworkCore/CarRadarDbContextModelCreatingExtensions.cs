using CarRadar.Listings;
using CarRadar.Locations;
using CarRadar.ScrapeRuns;
using CarRadar.Sources;
using CarRadar.Vehicles;
using Microsoft.EntityFrameworkCore;
using Volo.Abp;
using Volo.Abp.EntityFrameworkCore.Modeling;

namespace CarRadar.EntityFrameworkCore;

public static class CarRadarDbContextModelCreatingExtensions
{
    private const string Prefix = CarRadarConsts.DbTablePrefix;
    private const string? Schema = CarRadarConsts.DbSchema;

    public static void ConfigureCarRadar(this ModelBuilder builder)
    {
        Check.NotNull(builder, nameof(builder));

        builder.Entity<Source>(b =>
        {
            b.ToTable(Prefix + "Sources", Schema);
            b.ConfigureByConvention();
            b.Property(x => x.Name).IsRequired().HasMaxLength(SourceConsts.MaxNameLength);
            b.Property(x => x.BaseUrl).IsRequired().HasMaxLength(SourceConsts.MaxBaseUrlLength);
            b.Property(x => x.CronExpression).IsRequired().HasMaxLength(SourceConsts.MaxCronExpressionLength);
            b.Property(x => x.LastError).HasMaxLength(SourceConsts.MaxLastErrorLength);
            b.HasIndex(x => x.Name).IsUnique();
        });

        builder.Entity<Listing>(b =>
        {
            b.ToTable(Prefix + "Listings", Schema);
            b.ConfigureByConvention();
            b.Property(x => x.ExternalId).IsRequired().HasMaxLength(ListingConsts.MaxExternalIdLength);
            b.Property(x => x.SourceUrl).IsRequired().HasMaxLength(ListingConsts.MaxSourceUrlLength);
            b.Property(x => x.UrlHash).IsRequired().HasMaxLength(ListingConsts.UrlHashLength);
            b.Property(x => x.Title).HasMaxLength(ListingConsts.MaxTitleLength);
            b.Property(x => x.Make).HasMaxLength(ListingConsts.MaxMakeLength);
            b.Property(x => x.Model).HasMaxLength(ListingConsts.MaxModelLength);
            b.Property(x => x.Trim).HasMaxLength(ListingConsts.MaxTrimLength);
            b.Property(x => x.BodyType).HasMaxLength(ListingConsts.MaxBodyTypeLength);
            b.Property(x => x.Color).HasMaxLength(ListingConsts.MaxColorLength);
            b.Property(x => x.Governorate).HasMaxLength(ListingConsts.MaxGovernorateLength);
            b.Property(x => x.City).HasMaxLength(ListingConsts.MaxCityLength);
            b.Property(x => x.ImageUrl).HasMaxLength(ListingConsts.MaxImageUrlLength);
            b.Property(x => x.PriceText).HasMaxLength(ListingConsts.MaxRawTextLength);
            b.Property(x => x.KilometersText).HasMaxLength(ListingConsts.MaxRawTextLength);
            b.Property(x => x.YearText).HasMaxLength(ListingConsts.MaxRawTextLength);
            b.Property(x => x.LocationText).HasMaxLength(ListingConsts.MaxRawTextLength);
            b.Property(x => x.Price).HasPrecision(14, 2);
            b.Property(x => x.PreviousPrice).HasPrecision(14, 2);

            b.HasOne<Source>().WithMany().HasForeignKey(x => x.SourceId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<Governorate>().WithMany().HasForeignKey(x => x.GovernorateId).OnDelete(DeleteBehavior.SetNull);
            b.HasOne<City>().WithMany().HasForeignKey(x => x.CityId).OnDelete(DeleteBehavior.SetNull);

            b.HasIndex(x => new { x.SourceId, x.ExternalId }).IsUnique();
            b.HasIndex(x => x.UrlHash);
            b.HasIndex(x => new { x.Status, x.Price });
            b.HasIndex(x => new { x.Status, x.FirstSeenAt });
            b.HasIndex(x => new { x.Make, x.Model, x.Year });
            b.HasIndex(x => x.GovernorateId);
            b.HasIndex(x => x.PriceChangedAt);
            b.HasIndex(x => new { x.SourceId, x.Status, x.LastSeenAt });
        });

        builder.Entity<ListingPriceHistory>(b =>
        {
            b.ToTable(Prefix + "ListingPriceHistory", Schema);
            b.ConfigureByConvention();
            b.Property(x => x.Price).HasPrecision(14, 2);
            b.HasOne<Listing>().WithMany().HasForeignKey(x => x.ListingId).OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(x => new { x.ListingId, x.ObservedAt });
            b.HasIndex(x => x.ObservedAt);
        });

        builder.Entity<ListingFavorite>(b =>
        {
            b.ToTable(Prefix + "ListingFavorites", Schema);
            b.ConfigureByConvention();
            b.HasOne<Listing>().WithMany().HasForeignKey(x => x.ListingId).OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(x => new { x.UserId, x.ListingId }).IsUnique();
        });

        builder.Entity<ListingNote>(b =>
        {
            b.ToTable(Prefix + "ListingNotes", Schema);
            b.ConfigureByConvention();
            b.Property(x => x.Text).IsRequired().HasMaxLength(ListingConsts.MaxNoteLength);
            b.HasOne<Listing>().WithMany().HasForeignKey(x => x.ListingId).OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(x => new { x.ListingId, x.CreationTime });
        });

        builder.Entity<ScrapeRun>(b =>
        {
            b.ToTable(Prefix + "ScrapeRuns", Schema);
            b.ConfigureByConvention();
            b.Property(x => x.ErrorMessage).HasMaxLength(ScrapeRunConsts.MaxErrorMessageLength);
            b.HasOne<Source>().WithMany().HasForeignKey(x => x.SourceId).OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(x => new { x.SourceId, x.StartedAt });
        });

        builder.Entity<Governorate>(b =>
        {
            b.ToTable(Prefix + "Governorates", Schema);
            b.ConfigureByConvention();
            b.Property(x => x.Code).IsRequired().HasMaxLength(LocationConsts.MaxCodeLength);
            b.Property(x => x.NameEn).IsRequired().HasMaxLength(LocationConsts.MaxNameLength);
            b.Property(x => x.NameAr).IsRequired().HasMaxLength(LocationConsts.MaxNameLength);
            b.HasIndex(x => x.Code).IsUnique();
        });

        builder.Entity<City>(b =>
        {
            b.ToTable(Prefix + "Cities", Schema);
            b.ConfigureByConvention();
            b.Property(x => x.NameEn).IsRequired().HasMaxLength(LocationConsts.MaxNameLength);
            b.Property(x => x.NameAr).IsRequired().HasMaxLength(LocationConsts.MaxNameLength);
            b.HasOne<Governorate>().WithMany().HasForeignKey(x => x.GovernorateId).OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(x => new { x.GovernorateId, x.NameEn }).IsUnique();
        });

        builder.Entity<LocationAlias>(b =>
        {
            b.ToTable(Prefix + "LocationAliases", Schema);
            b.ConfigureByConvention();
            b.Property(x => x.Alias).IsRequired().HasMaxLength(LocationConsts.MaxAliasLength);
            b.HasOne<Governorate>().WithMany().HasForeignKey(x => x.GovernorateId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne<City>().WithMany().HasForeignKey(x => x.CityId).OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(x => new { x.Alias, x.GovernorateId, x.CityId }).IsUnique();
        });

        builder.Entity<CarMake>(b =>
        {
            b.ToTable(Prefix + "CarMakes", Schema);
            b.ConfigureByConvention();
            b.Property(x => x.NameEn).IsRequired().HasMaxLength(VehicleConsts.MaxNameLength);
            b.Property(x => x.NameAr).IsRequired().HasMaxLength(VehicleConsts.MaxNameLength);
            b.HasIndex(x => x.NameEn).IsUnique();
        });

        builder.Entity<CarModel>(b =>
        {
            b.ToTable(Prefix + "CarModels", Schema);
            b.ConfigureByConvention();
            b.Property(x => x.NameEn).IsRequired().HasMaxLength(VehicleConsts.MaxNameLength);
            b.Property(x => x.NameAr).IsRequired().HasMaxLength(VehicleConsts.MaxNameLength);
            b.HasOne<CarMake>().WithMany().HasForeignKey(x => x.MakeId).OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(x => new { x.MakeId, x.NameEn }).IsUnique();
        });

        builder.Entity<VehicleAlias>(b =>
        {
            b.ToTable(Prefix + "VehicleAliases", Schema);
            b.ConfigureByConvention();
            b.Property(x => x.Alias).IsRequired().HasMaxLength(VehicleConsts.MaxAliasLength);
            b.HasOne<CarMake>().WithMany().HasForeignKey(x => x.MakeId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne<CarModel>().WithMany().HasForeignKey(x => x.ModelId).OnDelete(DeleteBehavior.Cascade);
            b.HasIndex(x => new { x.Alias, x.MakeId, x.ModelId }).IsUnique();
        });
    }
}
