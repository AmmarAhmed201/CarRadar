using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace CarRadar.Migrations
{
    /// <inheritdoc />
    public partial class AddCarRadarDomain : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AppCarMakes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    NameEn = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    NameAr = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppCarMakes", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AppGovernorates",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Code = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    NameEn = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    NameAr = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppGovernorates", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AppSources",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    BaseUrl = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    IsEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    Strategy = table.Column<int>(type: "integer", nullable: false),
                    CronExpression = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    MaxPages = table.Column<int>(type: "integer", nullable: false),
                    LastRunAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    LastStatus = table.Column<int>(type: "integer", nullable: true),
                    LastError = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    ExtraProperties = table.Column<string>(type: "text", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uuid", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uuid", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    DeleterId = table.Column<Guid>(type: "uuid", nullable: true),
                    DeletionTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppSources", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AppCarModels",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    MakeId = table.Column<int>(type: "integer", nullable: false),
                    NameEn = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    NameAr = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppCarModels", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AppCarModels_AppCarMakes_MakeId",
                        column: x => x.MakeId,
                        principalTable: "AppCarMakes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AppCities",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    GovernorateId = table.Column<int>(type: "integer", nullable: false),
                    NameEn = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    NameAr = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppCities", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AppCities_AppGovernorates_GovernorateId",
                        column: x => x.GovernorateId,
                        principalTable: "AppGovernorates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AppScrapeRuns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SourceId = table.Column<Guid>(type: "uuid", nullable: false),
                    StartedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    FinishedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    TriggeredManually = table.Column<bool>(type: "boolean", nullable: false),
                    PagesFetched = table.Column<int>(type: "integer", nullable: false),
                    ListingsFound = table.Column<int>(type: "integer", nullable: false),
                    NewCount = table.Column<int>(type: "integer", nullable: false),
                    UpdatedCount = table.Column<int>(type: "integer", nullable: false),
                    PriceChangedCount = table.Column<int>(type: "integer", nullable: false),
                    RemovedCount = table.Column<int>(type: "integer", nullable: false),
                    ErrorMessage = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    ExtraProperties = table.Column<string>(type: "text", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppScrapeRuns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AppScrapeRuns_AppSources_SourceId",
                        column: x => x.SourceId,
                        principalTable: "AppSources",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AppVehicleAliases",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Alias = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    MakeId = table.Column<int>(type: "integer", nullable: false),
                    ModelId = table.Column<int>(type: "integer", nullable: true),
                    TitleSafe = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppVehicleAliases", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AppVehicleAliases_AppCarMakes_MakeId",
                        column: x => x.MakeId,
                        principalTable: "AppCarMakes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AppVehicleAliases_AppCarModels_ModelId",
                        column: x => x.ModelId,
                        principalTable: "AppCarModels",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AppListings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SourceId = table.Column<Guid>(type: "uuid", nullable: false),
                    ExternalId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    SourceUrl = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: false),
                    UrlHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Title = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                    Make = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    Model = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    Trim = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    Year = table.Column<int>(type: "integer", nullable: true),
                    Kilometers = table.Column<int>(type: "integer", nullable: true),
                    Transmission = table.Column<int>(type: "integer", nullable: true),
                    FuelType = table.Column<int>(type: "integer", nullable: true),
                    BodyType = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    Color = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    Price = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: true),
                    IsNegotiable = table.Column<bool>(type: "boolean", nullable: false),
                    PreviousPrice = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: true),
                    PriceChangedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    GovernorateId = table.Column<int>(type: "integer", nullable: true),
                    Governorate = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    CityId = table.Column<int>(type: "integer", nullable: true),
                    City = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    SellerType = table.Column<int>(type: "integer", nullable: true),
                    ImageUrl = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: true),
                    FirstSeenAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    LastSeenAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    RemovedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    MissedRunCount = table.Column<int>(type: "integer", nullable: false),
                    PriceText = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    KilometersText = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    YearText = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    LocationText = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    RawJson = table.Column<string>(type: "text", nullable: true),
                    ExtraProperties = table.Column<string>(type: "text", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uuid", nullable: true),
                    LastModificationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: true),
                    LastModifierId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppListings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AppListings_AppCities_CityId",
                        column: x => x.CityId,
                        principalTable: "AppCities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_AppListings_AppGovernorates_GovernorateId",
                        column: x => x.GovernorateId,
                        principalTable: "AppGovernorates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_AppListings_AppSources_SourceId",
                        column: x => x.SourceId,
                        principalTable: "AppSources",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AppLocationAliases",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Alias = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    GovernorateId = table.Column<int>(type: "integer", nullable: false),
                    CityId = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppLocationAliases", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AppLocationAliases_AppCities_CityId",
                        column: x => x.CityId,
                        principalTable: "AppCities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AppLocationAliases_AppGovernorates_GovernorateId",
                        column: x => x.GovernorateId,
                        principalTable: "AppGovernorates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AppListingFavorites",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ListingId = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppListingFavorites", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AppListingFavorites_AppListings_ListingId",
                        column: x => x.ListingId,
                        principalTable: "AppListings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AppListingNotes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ListingId = table.Column<Guid>(type: "uuid", nullable: false),
                    Text = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    CreationTime = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    CreatorId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppListingNotes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AppListingNotes_AppListings_ListingId",
                        column: x => x.ListingId,
                        principalTable: "AppListings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "AppListingPriceHistory",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ListingId = table.Column<Guid>(type: "uuid", nullable: false),
                    Price = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    ObservedAt = table.Column<DateTime>(type: "timestamp without time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppListingPriceHistory", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AppListingPriceHistory_AppListings_ListingId",
                        column: x => x.ListingId,
                        principalTable: "AppListings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AppCarMakes_NameEn",
                table: "AppCarMakes",
                column: "NameEn",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AppCarModels_MakeId_NameEn",
                table: "AppCarModels",
                columns: new[] { "MakeId", "NameEn" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AppCities_GovernorateId_NameEn",
                table: "AppCities",
                columns: new[] { "GovernorateId", "NameEn" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AppGovernorates_Code",
                table: "AppGovernorates",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AppListingFavorites_ListingId",
                table: "AppListingFavorites",
                column: "ListingId");

            migrationBuilder.CreateIndex(
                name: "IX_AppListingFavorites_UserId_ListingId",
                table: "AppListingFavorites",
                columns: new[] { "UserId", "ListingId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AppListingNotes_ListingId_CreationTime",
                table: "AppListingNotes",
                columns: new[] { "ListingId", "CreationTime" });

            migrationBuilder.CreateIndex(
                name: "IX_AppListingPriceHistory_ListingId_ObservedAt",
                table: "AppListingPriceHistory",
                columns: new[] { "ListingId", "ObservedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_AppListingPriceHistory_ObservedAt",
                table: "AppListingPriceHistory",
                column: "ObservedAt");

            migrationBuilder.CreateIndex(
                name: "IX_AppListings_CityId",
                table: "AppListings",
                column: "CityId");

            migrationBuilder.CreateIndex(
                name: "IX_AppListings_GovernorateId",
                table: "AppListings",
                column: "GovernorateId");

            migrationBuilder.CreateIndex(
                name: "IX_AppListings_Make_Model_Year",
                table: "AppListings",
                columns: new[] { "Make", "Model", "Year" });

            migrationBuilder.CreateIndex(
                name: "IX_AppListings_PriceChangedAt",
                table: "AppListings",
                column: "PriceChangedAt");

            migrationBuilder.CreateIndex(
                name: "IX_AppListings_SourceId_ExternalId",
                table: "AppListings",
                columns: new[] { "SourceId", "ExternalId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AppListings_SourceId_Status_LastSeenAt",
                table: "AppListings",
                columns: new[] { "SourceId", "Status", "LastSeenAt" });

            migrationBuilder.CreateIndex(
                name: "IX_AppListings_Status_FirstSeenAt",
                table: "AppListings",
                columns: new[] { "Status", "FirstSeenAt" });

            migrationBuilder.CreateIndex(
                name: "IX_AppListings_Status_Price",
                table: "AppListings",
                columns: new[] { "Status", "Price" });

            migrationBuilder.CreateIndex(
                name: "IX_AppListings_UrlHash",
                table: "AppListings",
                column: "UrlHash");

            migrationBuilder.CreateIndex(
                name: "IX_AppLocationAliases_Alias_GovernorateId_CityId",
                table: "AppLocationAliases",
                columns: new[] { "Alias", "GovernorateId", "CityId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AppLocationAliases_CityId",
                table: "AppLocationAliases",
                column: "CityId");

            migrationBuilder.CreateIndex(
                name: "IX_AppLocationAliases_GovernorateId",
                table: "AppLocationAliases",
                column: "GovernorateId");

            migrationBuilder.CreateIndex(
                name: "IX_AppScrapeRuns_SourceId_StartedAt",
                table: "AppScrapeRuns",
                columns: new[] { "SourceId", "StartedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_AppSources_Name",
                table: "AppSources",
                column: "Name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AppVehicleAliases_Alias_MakeId_ModelId",
                table: "AppVehicleAliases",
                columns: new[] { "Alias", "MakeId", "ModelId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AppVehicleAliases_MakeId",
                table: "AppVehicleAliases",
                column: "MakeId");

            migrationBuilder.CreateIndex(
                name: "IX_AppVehicleAliases_ModelId",
                table: "AppVehicleAliases",
                column: "ModelId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AppListingFavorites");

            migrationBuilder.DropTable(
                name: "AppListingNotes");

            migrationBuilder.DropTable(
                name: "AppListingPriceHistory");

            migrationBuilder.DropTable(
                name: "AppLocationAliases");

            migrationBuilder.DropTable(
                name: "AppScrapeRuns");

            migrationBuilder.DropTable(
                name: "AppVehicleAliases");

            migrationBuilder.DropTable(
                name: "AppListings");

            migrationBuilder.DropTable(
                name: "AppCarModels");

            migrationBuilder.DropTable(
                name: "AppCities");

            migrationBuilder.DropTable(
                name: "AppSources");

            migrationBuilder.DropTable(
                name: "AppCarMakes");

            migrationBuilder.DropTable(
                name: "AppGovernorates");
        }
    }
}
