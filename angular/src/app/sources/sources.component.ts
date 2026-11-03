import { LocalizationPipe, PagedResultDto } from '@abp/ng.core';
import { ToasterService } from '@abp/ng.theme.shared';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ScrapeRunDto, ScrapeRunStatus, SourceDto, SourceStrategy, UpdateSourceDto } from '../proxy/models';
import { SourceService } from '../proxy/services';
import { compact } from '../listings/listing-filters';
import { CairoDatePipe, NumPipe } from '../shared/format';

const RUNS_PAGE_SIZE = 20;

@Component({
  selector: 'app-sources',
  templateUrl: './sources.component.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, LocalizationPipe, CairoDatePipe, NumPipe],
})
export class SourcesComponent {
  private sourceService = inject(SourceService);
  private toaster = inject(ToasterService);

  protected readonly sources = signal<SourceDto[]>([]);
  protected readonly runs = signal<PagedResultDto<ScrapeRunDto>>({ totalCount: 0, items: [] });
  protected readonly runsPage = signal(1);
  protected readonly runsSource = signal<string | undefined>(undefined);
  protected readonly runsPageCount = computed(() => Math.max(1, Math.ceil(this.runs().totalCount / RUNS_PAGE_SIZE)));

  protected readonly editingId = signal<string | null>(null);
  protected edit: UpdateSourceDto = { isEnabled: true, cronExpression: '', maxPages: 20 };
  protected readonly busy = signal(false);

  protected readonly ScrapeRunStatus = ScrapeRunStatus;
  protected readonly SourceStrategy = SourceStrategy;

  constructor() {
    this.loadSources();
    this.loadRuns();
  }

  protected statusClass(status?: ScrapeRunStatus): string {
    switch (status) {
      case ScrapeRunStatus.Succeeded:
        return 'text-bg-success';
      case ScrapeRunStatus.PartiallySucceeded:
        return 'text-bg-warning';
      case ScrapeRunStatus.Failed:
      case ScrapeRunStatus.Blocked:
        return 'text-bg-danger';
      case ScrapeRunStatus.Running:
        return 'text-bg-info';
      default:
        return 'text-bg-secondary';
    }
  }

  protected startEdit(source: SourceDto): void {
    this.edit = { isEnabled: source.isEnabled, cronExpression: source.cronExpression, maxPages: source.maxPages };
    this.editingId.set(source.id);
  }

  protected save(source: SourceDto): void {
    this.busy.set(true);
    this.sourceService.update(source.id, this.edit).subscribe({
      next: updated => {
        this.sources.update(list => list.map(s => (s.id === updated.id ? updated : s)));
        this.editingId.set(null);
        this.busy.set(false);
        this.toaster.success('::Sources:Saved');
      },
      error: () => this.busy.set(false),
    });
  }

  protected runNow(source: SourceDto): void {
    this.sourceService.runNow(source.id).subscribe(() =>
      this.toaster.info('::Sources:RunQueued', undefined, { messageLocalizationParams: [source.name] }),
    );
  }

  protected filterRuns(sourceId: string | undefined): void {
    this.runsSource.set(sourceId);
    this.runsPage.set(1);
    this.loadRuns();
  }

  protected goToRunsPage(page: number): void {
    this.runsPage.set(page);
    this.loadRuns();
  }

  protected refresh(): void {
    this.loadSources();
    this.loadRuns();
  }

  protected duration(run: ScrapeRunDto): string | null {
    if (!run.finishedAt) {
      return null;
    }
    const seconds = Math.round((new Date(run.finishedAt).getTime() - new Date(run.startedAt).getTime()) / 1000);
    return seconds < 120 ? `${seconds}s` : `${Math.round(seconds / 60)}m`;
  }

  private loadSources(): void {
    this.sourceService.getList().subscribe(r => this.sources.set((r.items ?? []).filter(s => s.name !== 'Manual')));
  }

  private loadRuns(): void {
    this.sourceService
      .getRuns(compact({ sourceId: this.runsSource(), skipCount: (this.runsPage() - 1) * RUNS_PAGE_SIZE, maxResultCount: RUNS_PAGE_SIZE }))
      .subscribe(r => this.runs.set(r));
  }
}
