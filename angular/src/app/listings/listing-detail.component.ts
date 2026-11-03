import { LocalizationPipe } from '@abp/ng.core';
import { ConfirmationService, Confirmation } from '@abp/ng.theme.shared';
import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { forkJoin } from 'rxjs';
import {
  FuelType,
  ListingDetailDto,
  ListingNoteDto,
  ListingStatus,
  PriceHistoryPointDto,
  SellerType,
  TransmissionType,
} from '../proxy/models';
import { ListingService } from '../proxy/services';
import { CairoDatePipe, EgpPipe, NumPipe } from '../shared/format';
import { LookupsStore } from '../shared/lookups.store';
import { PriceChartComponent } from '../shared/price-chart.component';

@Component({
  selector: 'app-listing-detail',
  templateUrl: './listing-detail.component.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, RouterLink, LocalizationPipe, EgpPipe, NumPipe, CairoDatePipe, PriceChartComponent],
})
export class ListingDetailComponent {
  /** Route parameter (withComponentInputBinding). */
  readonly id = input.required<string>();

  private listingService = inject(ListingService);
  private confirmation = inject(ConfirmationService);
  private lookups = inject(LookupsStore);

  protected readonly listing = signal<ListingDetailDto | null>(null);
  protected readonly history = signal<PriceHistoryPointDto[]>([]);
  protected readonly notFound = signal(false);
  protected readonly showRaw = signal(false);
  protected readonly savingNote = signal(false);
  protected noteText = '';

  protected readonly ListingStatus = ListingStatus;
  protected readonly TransmissionType = TransmissionType;
  protected readonly FuelType = FuelType;
  protected readonly SellerType = SellerType;

  protected readonly heading = computed(() => {
    const l = this.listing();
    if (!l) {
      return null;
    }
    return [this.lookups.vehicle(l.make, l.model), l.trim, l.year].filter(v => v !== undefined && v !== null).join(' ') || l.title || null;
  });

  protected readonly prettyRaw = computed(() => {
    const raw = this.listing()?.rawJson;
    if (!raw) {
      return null;
    }
    try {
      return JSON.stringify(JSON.parse(raw), null, 2);
    } catch {
      return raw;
    }
  });

  ngOnInit(): void {
    forkJoin([
      this.listingService.get(this.id(), { skipHandleError: true }),
      this.listingService.getPriceHistory(this.id(), { skipHandleError: true }),
    ]).subscribe({
      next: ([listing, history]) => {
        this.listing.set(listing);
        this.history.set(history);
      },
      error: () => this.notFound.set(true),
    });
  }

  /** The raw price text adds nothing when it is just the same number ("385000" from structured data). */
  protected showPriceText(l: ListingDetailDto): boolean {
    if (!l.priceText) {
      return false;
    }
    return l.price == null || Number(l.priceText.replace(/[\s,]/g, '')) !== l.price;
  }

  protected place(l: ListingDetailDto): string | null {
    return this.lookups.place(l);
  }

  protected toggleFavorite(): void {
    const l = this.listing();
    if (!l) {
      return;
    }
    this.listingService.markFavorite(l.id, !l.isFavorite).subscribe(() =>
      this.listing.set({ ...l, isFavorite: !l.isFavorite }),
    );
  }

  protected addNote(): void {
    const l = this.listing();
    const text = this.noteText.trim();
    if (!l || !text) {
      return;
    }
    this.savingNote.set(true);
    this.listingService.addNote(l.id, text).subscribe({
      next: note => {
        this.listing.set({ ...l, notes: [note, ...l.notes] });
        this.noteText = '';
        this.savingNote.set(false);
      },
      error: () => this.savingNote.set(false),
    });
  }

  protected deleteNote(note: ListingNoteDto): void {
    const l = this.listing();
    if (!l) {
      return;
    }
    this.confirmation.warn('::Note:DeleteConfirm', '::AreYouSure').subscribe(status => {
      if (status !== Confirmation.Status.confirm) {
        return;
      }
      this.listingService.deleteNote(l.id, note.id).subscribe(() =>
        this.listing.set({ ...l, notes: l.notes.filter(n => n.id !== note.id) }),
      );
    });
  }
}
