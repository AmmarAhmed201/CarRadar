// Mirrors the CarRadar application contracts (CarRadar.Application.Contracts).
// Written by hand in the shape `abp generate-proxy` produces; regenerate once the API runs.
import type { EntityDto, PagedResultDto, PagedResultRequestDto } from '@abp/ng.core';

export enum ListingStatus {
  Active = 0,
  Removed = 1,
  Sold = 2,
}

export enum SellerType {
  Individual = 0,
  Dealer = 1,
}

export enum TransmissionType {
  Manual = 0,
  Automatic = 1,
}

export enum FuelType {
  Gasoline = 0,
  Diesel = 1,
  NaturalGas = 2,
  Hybrid = 3,
  Electric = 4,
}

export enum SourceStrategy {
  Html = 0,
  JsonLd = 1,
  Api = 2,
  Headless = 3,
}

export enum ScrapeRunStatus {
  Running = 0,
  Succeeded = 1,
  PartiallySucceeded = 2,
  Failed = 3,
  Blocked = 4,
  Cancelled = 5,
}

export const ListingSorting = {
  Newest: 'newest',
  PriceAsc: 'price',
  PriceDesc: '-price',
  KilometersAsc: 'km',
  YearDesc: '-year',
  PriceDropped: 'dropped',
} as const;

export interface ListingDto extends EntityDto<string> {
  sourceId: string;
  sourceName?: string;
  sourceUrl: string;
  title?: string;
  make?: string;
  model?: string;
  trim?: string;
  year?: number;
  kilometers?: number;
  transmission?: TransmissionType;
  fuelType?: FuelType;
  price?: number;
  isNegotiable: boolean;
  previousPrice?: number;
  priceChangedAt?: string;
  governorateId?: number;
  governorate?: string;
  cityId?: number;
  city?: string;
  sellerType?: SellerType;
  imageUrl?: string;
  firstSeenAt: string;
  lastSeenAt: string;
  status: ListingStatus;
  priceText?: string;
  kilometersText?: string;
  yearText?: string;
  locationText?: string;
  isFavorite: boolean;
}

export interface ListingNoteDto extends EntityDto<string> {
  text: string;
  creationTime: string;
}

export interface ListingDetailDto extends ListingDto {
  bodyType?: string;
  color?: string;
  removedAt?: string;
  rawJson?: string;
  notes: ListingNoteDto[];
}

export interface PriceHistoryPointDto {
  price: number;
  observedAt: string;
}

export interface GetListingsInput extends PagedResultRequestDto {
  search?: string;
  make?: string;
  model?: string;
  yearMin?: number;
  yearMax?: number;
  priceMin?: number;
  priceMax?: number;
  kilometersMax?: number;
  governorateIds?: number[];
  cityId?: number;
  transmission?: TransmissionType;
  fuelType?: FuelType;
  sellerType?: SellerType;
  sourceIds?: string[];
  status?: ListingStatus;
  priceDroppedOnly?: boolean;
  favoritesOnly?: boolean;
  newWithinDays?: number;
  sorting?: string;
}

export interface CreateManualListingDto {
  sourceUrl: string;
  title?: string;
  price?: number;
  isNegotiable: boolean;
  make?: string;
  model?: string;
  year?: number;
  kilometers?: number;
  transmission?: TransmissionType;
  fuelType?: FuelType;
  governorateId?: number;
  cityId?: number;
  note?: string;
}

export interface CityDto {
  id: number;
  nameEn: string;
  nameAr: string;
}

export interface GovernorateDto {
  id: number;
  code: string;
  nameEn: string;
  nameAr: string;
  cities: CityDto[];
}

export interface ModelDto {
  id: number;
  nameEn: string;
  nameAr: string;
}

export interface MakeDto {
  id: number;
  nameEn: string;
  nameAr: string;
  models: ModelDto[];
}

export interface SourceDto extends EntityDto<string> {
  name: string;
  baseUrl: string;
  isEnabled: boolean;
  strategy: SourceStrategy;
  cronExpression: string;
  maxPages: number;
  lastRunAt?: string;
  lastStatus?: ScrapeRunStatus;
  lastError?: string;
  adapterEnabled: boolean;
}

export interface UpdateSourceDto {
  isEnabled: boolean;
  cronExpression: string;
  maxPages: number;
}

export interface ScrapeRunDto extends EntityDto<string> {
  sourceId: string;
  sourceName?: string;
  startedAt: string;
  finishedAt?: string;
  status: ScrapeRunStatus;
  triggeredManually: boolean;
  pagesFetched: number;
  listingsFound: number;
  newCount: number;
  updatedCount: number;
  priceChangedCount: number;
  removedCount: number;
  errorMessage?: string;
}

export interface GetScrapeRunsInput extends PagedResultRequestDto {
  sourceId?: string;
}

export type { PagedResultDto };

export interface DayCountDto {
  date: string;
  count: number;
}

export interface PriceBandDto {
  from: number;
  to?: number;
  count: number;
}

export interface SourceSummaryDto {
  id: string;
  name: string;
  isEnabled: boolean;
  activeCount: number;
  newLast7Days: number;
  lastRunAt?: string;
  lastStatus?: ScrapeRunStatus;
  lastError?: string;
}

export interface ModelSummaryDto {
  make: string;
  model: string;
  count: number;
  medianPrice: number;
}

export interface BestValueDto {
  listing: ListingDto;
  medianPrice: number;
  sampleSize: number;
  percentBelow: number;
  isSuspicious: boolean;
}

export interface DashboardDto {
  budget: number;
  bestValueThresholdPercent: number;
  activeCount: number;
  withinBudgetCount: number;
  newLast24Hours: number;
  newLast7Days: number;
  priceDropsLast7Days: number;
  removedLast7Days: number;
  newPerDay: DayCountDto[];
  priceBands: PriceBandDto[];
  sources: SourceSummaryDto[];
  topModelsWithinBudget: ModelSummaryDto[];
  recentPriceDrops: ListingDto[];
  bestValues: BestValueDto[];
}

export interface CarRadarSettingsDto {
  budgetMaxEgp: number;
  defaultGovernorates?: string;
  digestEnabled: boolean;
  digestEmail?: string;
  hasTelegramBotToken: boolean;
  telegramChatId?: string;
  missedRunsBeforeRemoved: number;
  bestValueThresholdPercent: number;
}

export interface UpdateCarRadarSettingsDto {
  budgetMaxEgp: number;
  defaultGovernorates?: string;
  digestEnabled: boolean;
  digestEmail?: string;
  /** Leave undefined to keep the stored token; an empty string removes it. */
  telegramBotToken?: string | null;
  telegramChatId?: string;
  missedRunsBeforeRemoved: number;
  bestValueThresholdPercent: number;
}
