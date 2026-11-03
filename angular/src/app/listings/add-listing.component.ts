import { LocalizationPipe } from '@abp/ng.core';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormsModule, NgForm } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { CreateManualListingDto, FuelType, TransmissionType } from '../proxy/models';
import { ListingService } from '../proxy/services';
import { EgpPipe } from '../shared/format';
import { LookupsStore } from '../shared/lookups.store';

/**
 * "Add listing by link": for Facebook Marketplace / group posts (which we never scrape) or any other site.
 * Only what the user types is saved; empty fields stay empty.
 */
@Component({
  selector: 'app-add-listing',
  templateUrl: './add-listing.component.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, RouterLink, LocalizationPipe, EgpPipe],
})
export class AddListingComponent {
  private listingService = inject(ListingService);
  private router = inject(Router);
  protected lookups = inject(LookupsStore);

  protected readonly governorates = toSignal(this.lookups.governorates$, { initialValue: [] });
  protected readonly makes = toSignal(this.lookups.makes$, { initialValue: [] });
  protected readonly transmissions = [TransmissionType.Automatic, TransmissionType.Manual];
  protected readonly fuels = [FuelType.Gasoline, FuelType.Diesel, FuelType.NaturalGas, FuelType.Hybrid, FuelType.Electric];
  protected readonly TransmissionType = TransmissionType;
  protected readonly FuelType = FuelType;
  protected readonly maxYear = new Date().getFullYear() + 1;

  protected model: CreateManualListingDto = { sourceUrl: '', isNegotiable: false };
  protected readonly saving = signal(false);

  private readonly governorateId = signal<number | undefined>(undefined);
  private readonly make = signal<string | undefined>(undefined);

  protected readonly cities = computed(() => this.governorates().find(g => g.id === this.governorateId())?.cities ?? []);
  protected readonly models = computed(() => {
    const make = (this.make() ?? '').trim().toLowerCase();
    return this.makes().find(m => m.nameEn.toLowerCase() === make || m.nameAr === this.make()?.trim())?.models ?? [];
  });

  protected readonly isFacebook = computed(() => /facebook\.com|fb\.com|fb\.me/i.test(this.url()));
  private readonly url = signal('');

  protected onUrlChange(value: string): void {
    this.model.sourceUrl = value;
    this.url.set(value ?? '');
  }

  protected onGovernorateChange(id: number | undefined): void {
    this.model.governorateId = id;
    this.model.cityId = undefined;
    this.governorateId.set(id);
  }

  protected onMakeChange(value: string): void {
    this.model.make = value;
    this.make.set(value);
  }

  protected save(form: NgForm): void {
    if (form.invalid || this.saving()) {
      form.control.markAllAsTouched();
      return;
    }

    this.saving.set(true);
    const input: CreateManualListingDto = { ...this.model, sourceUrl: this.model.sourceUrl.trim() };
    this.listingService.createManual(input).subscribe({
      next: created => this.router.navigate(['/listings', created.id]),
      error: () => this.saving.set(false),
    });
  }
}
