import { LocalizationPipe } from '@abp/ng.core';
import { ChangeDetectionStrategy, Component, inject, input, output, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ListingDto, ListingStatus, TransmissionType } from '../proxy/models';
import { ListingService } from '../proxy/services';
import { CairoDatePipe, EgpPipe, NumPipe } from '../shared/format';
import { LookupsStore } from '../shared/lookups.store';

/** One ad in the grid. Values the source did not give are shown as missing, with the raw text when there is one. */
@Component({
  selector: 'app-listing-card',
  templateUrl: './listing-card.component.html',
  styleUrls: ['./listing-card.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, LocalizationPipe, EgpPipe, NumPipe, CairoDatePipe],
})
export class ListingCardComponent {
  readonly listing = input.required<ListingDto>();
  readonly favoriteChanged = output<boolean>();

  private listingService = inject(ListingService);
  private lookups = inject(LookupsStore);
  protected readonly favoriteBusy = signal(false);
  protected readonly favorite = signal<boolean | null>(null);
  protected readonly imageFailed = signal(false);
  protected readonly ListingStatus = ListingStatus;
  protected readonly TransmissionType = TransmissionType;

  protected isFavorite(): boolean {
    return this.favorite() ?? this.listing().isFavorite;
  }

  protected heading(): string | null {
    const l = this.listing();
    const name = [this.lookups.vehicle(l.make, l.model), l.year].filter(v => v !== undefined && v !== null).join(' ');
    return name || l.title || null;
  }

  protected priceDrop(): number | null {
    const l = this.listing();
    return l.price != null && l.previousPrice != null && l.price < l.previousPrice ? l.previousPrice - l.price : null;
  }

  protected place(): string | null {
    return this.lookups.place(this.listing());
  }

  protected toggleFavorite(event: Event): void {
    event.preventDefault();
    event.stopPropagation();
    const next = !this.isFavorite();
    this.favoriteBusy.set(true);
    this.listingService.markFavorite(this.listing().id, next).subscribe({
      next: () => {
        this.favorite.set(next);
        this.favoriteChanged.emit(next);
        this.favoriteBusy.set(false);
      },
      error: () => this.favoriteBusy.set(false),
    });
  }
}
