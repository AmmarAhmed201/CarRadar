import { LocalizationService } from '@abp/ng.core';
import { Injectable, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { Observable, shareReplay } from 'rxjs';
import { GovernorateDto, MakeDto } from '../proxy/models';
import { LookupService } from '../proxy/services';
import { isArabic } from './format';

type Named = { nameEn: string; nameAr: string };

/** Governorates and makes change only when the seed data does, so they are loaded once per session. */
@Injectable({ providedIn: 'root' })
export class LookupsStore {
  private lookups = inject(LookupService);
  private localization = inject(LocalizationService);

  readonly governorates$: Observable<GovernorateDto[]> = this.lookups.getGovernorates().pipe(shareReplay(1));
  readonly makes$: Observable<MakeDto[]> = this.lookups.getMakes().pipe(shareReplay(1));

  private readonly governorates = toSignal(this.governorates$, { initialValue: [] });
  private readonly makes = toSignal(this.makes$, { initialValue: [] });

  private readonly governorateById = computed(() => new Map(this.governorates().map(g => [g.id, g as Named])));
  private readonly cityById = computed(() => new Map(this.governorates().flatMap(g => g.cities.map(c => [c.id, c as Named] as const))));
  private readonly makeByName = computed(() => new Map(this.makes().map(m => [m.nameEn, m])));

  name(item: Named): string {
    return isArabic(this.localization) ? item.nameAr : item.nameEn;
  }

  /** "6 أكتوبر، الجيزة" in Arabic. Listings store English names; ids give the localized ones. */
  place(l: { governorateId?: number; governorate?: string; cityId?: number; city?: string }): string | null {
    const city = l.cityId != null ? this.cityById().get(l.cityId) : undefined;
    const governorate = l.governorateId != null ? this.governorateById().get(l.governorateId) : undefined;
    const parts = [city ? this.name(city) : l.city, governorate ? this.name(governorate) : l.governorate];
    return parts.filter(Boolean).join('، ') || null;
  }

  /** Canonical make/model names are English; show the Arabic ones in Arabic. Unknown names stay as written. */
  vehicle(make?: string | null, model?: string | null): string | null {
    const m = make ? this.makeByName().get(make) : undefined;
    const modelDto = m && model ? m.models.find(x => x.nameEn === model) : undefined;
    const parts = [m ? this.name(m) : make, modelDto ? this.name(modelDto) : model];
    return parts.filter(Boolean).join(' ') || null;
  }
}
