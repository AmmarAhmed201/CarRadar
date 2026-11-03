import { ConfigStateService, LocalizationPipe, PermissionService, PagedResultDto } from '@abp/ng.core';
import { ChangeDetectionStrategy, Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { filter, finalize, map, switchMap, take, tap } from 'rxjs';
import {
  FuelType,
  ListingDto,
  ListingSorting,
  ListingStatus,
  SellerType,
  SourceDto,
  TransmissionType,
} from '../proxy/models';
import { ListingService, SourceService } from '../proxy/services';
import { EgpPipe } from '../shared/format';
import { LookupsStore } from '../shared/lookups.store';
import { ListingCardComponent } from './listing-card.component';
import {
  ListingFilters,
  PAGE_SIZE,
  compact,
  emptyFilters,
  filtersFromParams,
  filtersToInput,
  filtersToParams,
} from './listing-filters';

@Component({
  selector: 'app-listings',
  templateUrl: './listings.component.html',
  styleUrls: ['./listings.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, RouterLink, LocalizationPipe, EgpPipe, ListingCardComponent],
})
export class ListingsComponent {
  private route = inject(ActivatedRoute);
  private router = inject(Router);
  private listingService = inject(ListingService);
  private config = inject(ConfigStateService);
  private permissions = inject(PermissionService);
  protected lookups = inject(LookupsStore);

  protected readonly sortings = [
    { value: ListingSorting.Newest, key: '::Sort:Newest' },
    { value: ListingSorting.PriceAsc, key: '::Sort:PriceAsc' },
    { value: ListingSorting.PriceDesc, key: '::Sort:PriceDesc' },
    { value: ListingSorting.KilometersAsc, key: '::Sort:KilometersAsc' },
    { value: ListingSorting.YearDesc, key: '::Sort:YearDesc' },
    { value: ListingSorting.PriceDropped, key: '::Sort:PriceDropped' },
  ];
  protected readonly transmissions = [TransmissionType.Automatic, TransmissionType.Manual];
  protected readonly fuels = [FuelType.Gasoline, FuelType.Diesel, FuelType.NaturalGas, FuelType.Hybrid, FuelType.Electric];
  protected readonly sellers = [SellerType.Individual, SellerType.Dealer];
  protected readonly statuses = [ListingStatus.Active, ListingStatus.Removed, ListingStatus.Sold];
  protected readonly TransmissionType = TransmissionType;
  protected readonly FuelType = FuelType;
  protected readonly SellerType = SellerType;
  protected readonly ListingStatus = ListingStatus;

  protected readonly governorates = toSignal(this.lookups.governorates$, { initialValue: [] });
  protected readonly makes = toSignal(this.lookups.makes$, { initialValue: [] });
  protected readonly canManageSources = this.permissions.getGrantedPolicy('CarRadar.Sources.Manage');
  protected readonly canAddByLink = this.permissions.getGrantedPolicy('CarRadar.Listings.CreateManual');
  protected readonly sources = signal<SourceDto[]>([]);

  /** What the URL says; the list always reflects this. */
  protected readonly filters = signal<ListingFilters>(emptyFilters());
  /** What the user is editing in the filter panel; applied to the URL on "Apply". */
  protected draft: ListingFilters = emptyFilters();

  protected readonly result = signal<PagedResultDto<ListingDto>>({ totalCount: 0, items: [] });
  protected readonly loading = signal(false);
  protected readonly showFilters = signal(false);

  protected readonly pageCount = computed(() => Math.max(1, Math.ceil(this.result().totalCount / PAGE_SIZE)));
  protected readonly budget = Number(this.config.getSetting('CarRadar.BudgetMaxEgp')) || undefined;

  protected readonly cities = computed(() => {
    const ids = this.draftGovernorates();
    return this.governorates().filter(g => ids.includes(g.id)).flatMap(g => g.cities);
  });
  protected readonly models = computed(() => this.makes().find(m => m.nameEn === this.draftMake())?.models ?? []);

  // The two draft values the dependent dropdowns need, mirrored as signals.
  private readonly draftGovernorates = signal<number[]>([]);
  private readonly draftMake = signal<string | undefined>(undefined);

  constructor() {
    if (this.canManageSources) {
      inject(SourceService).getList().subscribe(r => this.sources.set(r.items ?? []));
    }

    this.route.queryParamMap
      .pipe(
        filter(params => {
          if (params.keys.length > 0) {
            return true;
          }
          // Nothing loads until the defaults are in the URL; that navigation comes back through here.
          this.applyFirstVisitDefaults();
          return false;
        }),
        map(params => filtersFromParams(params)),
        tap(filters => {
          this.filters.set(filters);
          this.setDraft(filters);
        }),
        switchMap(filters => {
          this.loading.set(true);
          return this.listingService
            .getList(compact(filtersToInput(filters)))
            .pipe(finalize(() => this.loading.set(false)));
        }),
        takeUntilDestroyed(inject(DestroyRef)),
      )
      .subscribe(result => this.result.set(result));
  }

  protected apply(): void {
    this.navigate({ ...this.draft, page: 1 });
    this.showFilters.set(false);
  }

  protected reset(): void {
    this.navigate({ ...emptyFilters(), sort: this.filters().sort });
  }

  protected setSort(sort: string): void {
    this.navigate({ ...this.filters(), sort, page: 1 });
  }

  protected goToPage(page: number): void {
    this.navigate({ ...this.filters(), page });
    window.scrollTo({ top: 0, behavior: 'smooth' });
  }

  protected toggleGovernorate(id: number, checked: boolean): void {
    const gov = checked ? [...this.draft.gov, id] : this.draft.gov.filter(g => g !== id);
    this.draft = { ...this.draft, gov, city: undefined };
    this.draftGovernorates.set(gov);
  }

  protected toggleSource(id: string, checked: boolean): void {
    this.draft = { ...this.draft, src: checked ? [...this.draft.src, id] : this.draft.src.filter(s => s !== id) };
  }

  protected onMakeChange(make: string | undefined): void {
    this.draft = { ...this.draft, make: make || undefined, model: undefined };
    this.draftMake.set(this.draft.make);
  }

  protected useBudget(): void {
    this.draft = { ...this.draft, priceMax: this.budget };
  }

  protected onFavoriteChanged(listing: ListingDto, isFavorite: boolean): void {
    if (this.filters().fav && !isFavorite) {
      this.result.update(r => ({ totalCount: r.totalCount - 1, items: r.items.filter(i => i.id !== listing.id) }));
    }
  }

  protected activeFilterCount(): number {
    const f = this.filters();
    return [f.q, f.make, f.model, f.yearMin, f.yearMax, f.priceMin, f.priceMax, f.kmMax, f.city, f.trans, f.fuel, f.seller, f.newDays]
      .filter(v => v !== undefined).length
      + (f.gov.length ? 1 : 0) + (f.src.length ? 1 : 0) + (f.dropped ? 1 : 0) + (f.fav ? 1 : 0)
      + (f.status !== ListingStatus.Active ? 1 : 0);
  }

  private setDraft(filters: ListingFilters): void {
    this.draft = { ...filters, gov: [...filters.gov], src: [...filters.src] };
    this.draftGovernorates.set(this.draft.gov);
    this.draftMake.set(this.draft.make);
  }

  /** First visit (no query string at all): start from the budget and default governorates in Settings. */
  private applyFirstVisitDefaults(): void {
    const defaults = emptyFilters();
    defaults.priceMax = this.budget;

    const codes = (this.config.getSetting('CarRadar.DefaultGovernorates') ?? '')
      .split(',').map(c => c.trim().toUpperCase()).filter(Boolean);
    if (codes.length === 0) {
      this.navigate(defaults, true);
      return;
    }

    this.lookups.governorates$.pipe(take(1)).subscribe(all => {
      defaults.gov = all.filter(g => codes.includes(g.code.toUpperCase())).map(g => g.id);
      this.navigate(defaults, true);
    });
  }

  private navigate(filters: ListingFilters, replaceUrl = false): void {
    this.router.navigate([], { relativeTo: this.route, queryParams: filtersToParams(filters), replaceUrl });
  }
}
