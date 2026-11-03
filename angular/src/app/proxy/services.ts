import { ListResultDto, PagedResultDto, Rest, RestService } from '@abp/ng.core';
import { Injectable, inject } from '@angular/core';
import type {
  CarRadarSettingsDto,
  DashboardDto,
  UpdateCarRadarSettingsDto,
  CreateManualListingDto,
  GetListingsInput,
  GetScrapeRunsInput,
  GovernorateDto,
  ListingDetailDto,
  ListingDto,
  ListingNoteDto,
  MakeDto,
  PriceHistoryPointDto,
  ScrapeRunDto,
  SourceDto,
  UpdateSourceDto,
} from './models';

// Routes follow ABP's auto API controllers: /api/app/{service}/{action}.

@Injectable({ providedIn: 'root' })
export class ListingService {
  private rest = inject(RestService);
  apiName = 'Default';

  getList = (input: GetListingsInput, config?: Partial<Rest.Config>) =>
    this.rest.request<any, PagedResultDto<ListingDto>>(
      { method: 'GET', url: '/api/app/listing', params: { ...input } },
      { apiName: this.apiName, ...config },
    );

  get = (id: string, config?: Partial<Rest.Config>) =>
    this.rest.request<any, ListingDetailDto>(
      { method: 'GET', url: `/api/app/listing/${id}` },
      { apiName: this.apiName, ...config },
    );

  getPriceHistory = (id: string, config?: Partial<Rest.Config>) =>
    this.rest.request<any, PriceHistoryPointDto[]>(
      { method: 'GET', url: `/api/app/listing/${id}/price-history` },
      { apiName: this.apiName, ...config },
    );

  createManual = (input: CreateManualListingDto, config?: Partial<Rest.Config>) =>
    this.rest.request<CreateManualListingDto, ListingDetailDto>(
      { method: 'POST', url: '/api/app/listing/manual', body: input },
      { apiName: this.apiName, ...config },
    );

  markFavorite = (id: string, isFavorite: boolean, config?: Partial<Rest.Config>) =>
    this.rest.request<any, void>(
      { method: 'POST', url: `/api/app/listing/${id}/mark-favorite`, params: { isFavorite } },
      { apiName: this.apiName, ...config },
    );

  addNote = (id: string, text: string, config?: Partial<Rest.Config>) =>
    this.rest.request<any, ListingNoteDto>(
      { method: 'POST', url: `/api/app/listing/${id}/note`, body: { text } },
      { apiName: this.apiName, ...config },
    );

  deleteNote = (id: string, noteId: string, config?: Partial<Rest.Config>) =>
    this.rest.request<any, void>(
      { method: 'DELETE', url: `/api/app/listing/${id}/note/${noteId}` },
      { apiName: this.apiName, ...config },
    );
}

@Injectable({ providedIn: 'root' })
export class LookupService {
  private rest = inject(RestService);
  apiName = 'Default';

  getGovernorates = (config?: Partial<Rest.Config>) =>
    this.rest.request<any, GovernorateDto[]>(
      { method: 'GET', url: '/api/app/lookup/governorates' },
      { apiName: this.apiName, ...config },
    );

  getMakes = (config?: Partial<Rest.Config>) =>
    this.rest.request<any, MakeDto[]>(
      { method: 'GET', url: '/api/app/lookup/makes' },
      { apiName: this.apiName, ...config },
    );
}

@Injectable({ providedIn: 'root' })
export class SourceService {
  private rest = inject(RestService);
  apiName = 'Default';

  getList = (config?: Partial<Rest.Config>) =>
    this.rest.request<any, ListResultDto<SourceDto>>(
      { method: 'GET', url: '/api/app/source' },
      { apiName: this.apiName, ...config },
    );

  update = (id: string, input: UpdateSourceDto, config?: Partial<Rest.Config>) =>
    this.rest.request<UpdateSourceDto, SourceDto>(
      { method: 'PUT', url: `/api/app/source/${id}`, body: input },
      { apiName: this.apiName, ...config },
    );

  runNow = (id: string, config?: Partial<Rest.Config>) =>
    this.rest.request<any, void>(
      { method: 'POST', url: `/api/app/source/${id}/run-now` },
      { apiName: this.apiName, ...config },
    );

  getRuns = (input: GetScrapeRunsInput, config?: Partial<Rest.Config>) =>
    this.rest.request<any, PagedResultDto<ScrapeRunDto>>(
      { method: 'GET', url: '/api/app/source/runs', params: { ...input } },
      { apiName: this.apiName, ...config },
    );
}

@Injectable({ providedIn: 'root' })
export class DashboardService {
  private rest = inject(RestService);
  apiName = 'Default';

  get = (config?: Partial<Rest.Config>) =>
    this.rest.request<any, DashboardDto>(
      { method: 'GET', url: '/api/app/dashboard' },
      { apiName: this.apiName, ...config },
    );
}

@Injectable({ providedIn: 'root' })
export class CarRadarSettingsService {
  private rest = inject(RestService);
  apiName = 'Default';

  get = (config?: Partial<Rest.Config>) =>
    this.rest.request<any, CarRadarSettingsDto>(
      { method: 'GET', url: '/api/app/car-radar-settings' },
      { apiName: this.apiName, ...config },
    );

  update = (input: UpdateCarRadarSettingsDto, config?: Partial<Rest.Config>) =>
    this.rest.request<UpdateCarRadarSettingsDto, void>(
      { method: 'PUT', url: '/api/app/car-radar-settings', body: input },
      { apiName: this.apiName, ...config },
    );

  sendTestDigest = (config?: Partial<Rest.Config>) =>
    this.rest.request<any, string[]>(
      { method: 'POST', url: '/api/app/car-radar-settings/send-test-digest' },
      { apiName: this.apiName, ...config },
    );
}
