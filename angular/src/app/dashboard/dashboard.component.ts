import { LocalizationPipe, PermissionService } from '@abp/ng.core';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { DashboardDto, ListingDto, ScrapeRunStatus } from '../proxy/models';
import { DashboardService } from '../proxy/services';
import { CairoDatePipe, EgpPipe, NumPipe } from '../shared/format';
import { LookupsStore } from '../shared/lookups.store';
import { NewPerDayChartComponent, PriceBandsChartComponent } from './dashboard-charts';

@Component({
  selector: 'app-dashboard',
  templateUrl: './dashboard.component.html',
  styleUrls: ['./dashboard.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [RouterLink, LocalizationPipe, EgpPipe, NumPipe, CairoDatePipe, NewPerDayChartComponent, PriceBandsChartComponent],
})
export class DashboardComponent {
  private dashboardService = inject(DashboardService);
  protected lookups = inject(LookupsStore);

  protected readonly data = signal<DashboardDto | null>(null);
  protected readonly failed = signal(false);
  protected readonly showDayTable = signal(false);
  protected readonly showBandTable = signal(false);
  protected readonly canManageSources = inject(PermissionService).getGrantedPolicy('CarRadar.Sources.Manage');
  protected readonly ScrapeRunStatus = ScrapeRunStatus;

  constructor() {
    this.load();
  }

  protected load(): void {
    this.failed.set(false);
    this.dashboardService.get().subscribe({
      next: d => this.data.set(d),
      error: () => this.failed.set(true),
    });
  }

  protected name(l: ListingDto): string {
    return [this.lookups.vehicle(l.make, l.model), l.year].filter(v => v != null && v !== '').join(' ') || l.title || '—';
  }

  protected budgetQuery(d: DashboardDto) {
    return { priceMax: d.budget, sort: 'newest' };
  }

  /** Status is shown as icon + word, never color alone. */
  protected health(status?: ScrapeRunStatus): { icon: string; css: string; key: string } {
    switch (status) {
      case ScrapeRunStatus.Succeeded:
        return { icon: 'fa-circle-check', css: 'text-success', key: '::Enum:ScrapeRunStatus.Succeeded' };
      case ScrapeRunStatus.PartiallySucceeded:
        return { icon: 'fa-circle-half-stroke', css: 'text-warning', key: '::Enum:ScrapeRunStatus.PartiallySucceeded' };
      case ScrapeRunStatus.Blocked:
        return { icon: 'fa-ban', css: 'text-danger', key: '::Enum:ScrapeRunStatus.Blocked' };
      case ScrapeRunStatus.Failed:
        return { icon: 'fa-circle-xmark', css: 'text-danger', key: '::Enum:ScrapeRunStatus.Failed' };
      case ScrapeRunStatus.Running:
        return { icon: 'fa-spinner', css: 'text-info', key: '::Enum:ScrapeRunStatus.Running' };
      default:
        return { icon: 'fa-circle-minus', css: 'text-muted', key: '::Sources:Never' };
    }
  }
}
