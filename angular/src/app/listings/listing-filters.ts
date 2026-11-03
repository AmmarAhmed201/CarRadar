import { ParamMap, Params } from '@angular/router';
import { FuelType, GetListingsInput, ListingSorting, ListingStatus, SellerType, TransmissionType } from '../proxy/models';

/**
 * The listings filter as it lives in the URL query string, so a filtered view can be bookmarked or shared.
 * Short keys keep links readable: ?priceMax=500000&gov=1,2&sort=price
 */
export interface ListingFilters {
  q?: string;
  make?: string;
  model?: string;
  yearMin?: number;
  yearMax?: number;
  priceMin?: number;
  priceMax?: number;
  kmMax?: number;
  gov: number[];
  city?: number;
  trans?: TransmissionType;
  fuel?: FuelType;
  seller?: SellerType;
  src: string[];
  status: ListingStatus;
  dropped: boolean;
  fav: boolean;
  newDays?: number;
  sort: string;
  page: number;
}

export const PAGE_SIZE = 24;

export function emptyFilters(): ListingFilters {
  return { gov: [], src: [], status: ListingStatus.Active, dropped: false, fav: false, sort: ListingSorting.Newest, page: 1 };
}

export function filtersFromParams(params: ParamMap): ListingFilters {
  const num = (key: string) => {
    const raw = params.get(key);
    if (raw === null || raw.trim() === '') {
      return undefined;
    }
    const value = Number(raw);
    return Number.isFinite(value) ? value : undefined;
  };
  const text = (key: string) => params.get(key)?.trim() || undefined;
  const list = (key: string) => (params.get(key) ?? '').split(',').map(s => s.trim()).filter(Boolean);
  const sort = params.get('sort');

  return {
    q: text('q'),
    make: text('make'),
    model: text('model'),
    yearMin: num('yearMin'),
    yearMax: num('yearMax'),
    priceMin: num('priceMin'),
    priceMax: num('priceMax'),
    kmMax: num('kmMax'),
    gov: list('gov').map(Number).filter(Number.isInteger),
    city: num('city'),
    trans: num('trans'),
    fuel: num('fuel'),
    seller: num('seller'),
    src: list('src'),
    status: num('status') ?? ListingStatus.Active,
    dropped: params.get('dropped') === '1',
    fav: params.get('fav') === '1',
    newDays: num('new'),
    sort: sort && Object.values(ListingSorting).includes(sort as never) ? sort : ListingSorting.Newest,
    page: Math.max(1, num('page') ?? 1),
  };
}

/** Only set values go into the URL; "sort" is always written so an empty query string means "first visit". */
export function filtersToParams(f: ListingFilters): Params {
  const params: Params = {};
  const set = (key: string, value: unknown) => {
    if (value !== undefined && value !== null && value !== '' && !(Array.isArray(value) && value.length === 0)) {
      params[key] = Array.isArray(value) ? value.join(',') : String(value);
    }
  };

  set('q', f.q);
  set('make', f.make);
  set('model', f.model);
  set('yearMin', f.yearMin);
  set('yearMax', f.yearMax);
  set('priceMin', f.priceMin);
  set('priceMax', f.priceMax);
  set('kmMax', f.kmMax);
  set('gov', f.gov);
  set('city', f.city);
  set('trans', f.trans);
  set('fuel', f.fuel);
  set('seller', f.seller);
  set('src', f.src);
  if (f.status !== ListingStatus.Active) {
    set('status', f.status);
  }
  if (f.dropped) {
    params['dropped'] = '1';
  }
  if (f.fav) {
    params['fav'] = '1';
  }
  set('new', f.newDays);
  params['sort'] = f.sort;
  if (f.page > 1) {
    params['page'] = String(f.page);
  }
  return params;
}

export function filtersToInput(f: ListingFilters): GetListingsInput {
  return {
    search: f.q,
    make: f.make,
    model: f.model,
    yearMin: f.yearMin,
    yearMax: f.yearMax,
    priceMin: f.priceMin,
    priceMax: f.priceMax,
    kilometersMax: f.kmMax,
    governorateIds: f.gov.length ? f.gov : undefined,
    cityId: f.city,
    transmission: f.trans,
    fuelType: f.fuel,
    sellerType: f.seller,
    sourceIds: f.src.length ? f.src : undefined,
    status: f.status,
    priceDroppedOnly: f.dropped || undefined,
    favoritesOnly: f.fav || undefined,
    newWithinDays: f.newDays,
    sorting: f.sort,
    skipCount: (f.page - 1) * PAGE_SIZE,
    maxResultCount: PAGE_SIZE,
  };
}

/** Drops keys whose value is undefined, so the request has no "priceMax=undefined". */
export function compact<T extends object>(input: T): T {
  return Object.fromEntries(Object.entries(input).filter(([, v]) => v !== undefined && v !== null && v !== '')) as T;
}
