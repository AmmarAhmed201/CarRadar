import { LocalizationPipe } from '@abp/ng.core';
import { ToasterService } from '@abp/ng.theme.shared';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormsModule, NgForm } from '@angular/forms';
import { CarRadarSettingsDto, UpdateCarRadarSettingsDto } from '../proxy/models';
import { CarRadarSettingsService } from '../proxy/services';
import { EgpPipe } from '../shared/format';

/** The CarRadar tab under Settings: budget, default governorates, digest and Telegram, removal and best-value rules. */
@Component({
  selector: 'app-car-radar-settings',
  templateUrl: './car-radar-settings.component.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [FormsModule, LocalizationPipe, EgpPipe],
})
export class CarRadarSettingsComponent {
  private settingsService = inject(CarRadarSettingsService);
  private toaster = inject(ToasterService);

  protected readonly loaded = signal<CarRadarSettingsDto | null>(null);
  protected readonly saving = signal(false);
  protected readonly testing = signal(false);
  protected readonly testResults = signal<string[]>([]);

  protected model: UpdateCarRadarSettingsDto = {
    budgetMaxEgp: 500000,
    digestEnabled: true,
    missedRunsBeforeRemoved: 3,
    bestValueThresholdPercent: 15,
  };

  /** A new token typed by the user; empty input means "keep the stored one". */
  protected newToken = '';
  protected removeToken = false;

  constructor() {
    this.settingsService.get().subscribe(s => {
      this.loaded.set(s);
      this.model = {
        budgetMaxEgp: s.budgetMaxEgp,
        defaultGovernorates: s.defaultGovernorates,
        digestEnabled: s.digestEnabled,
        digestEmail: s.digestEmail,
        telegramChatId: s.telegramChatId,
        missedRunsBeforeRemoved: s.missedRunsBeforeRemoved,
        bestValueThresholdPercent: s.bestValueThresholdPercent,
      };
    });
  }

  protected save(form: NgForm): void {
    if (form.invalid) {
      form.control.markAllAsTouched();
      return;
    }

    this.saving.set(true);
    const input: UpdateCarRadarSettingsDto = {
      ...this.model,
      telegramBotToken: this.removeToken ? '' : this.newToken.trim() || null,
    };
    this.settingsService.update(input).subscribe({
      next: () => {
        this.saving.set(false);
        this.newToken = '';
        this.removeToken = false;
        this.loaded.update(s => (s ? { ...s, hasTelegramBotToken: input.telegramBotToken === null ? s.hasTelegramBotToken : !!input.telegramBotToken } : s));
        this.toaster.success('::Sources:Saved');
      },
      error: () => this.saving.set(false),
    });
  }

  protected sendTest(): void {
    this.testing.set(true);
    this.testResults.set([]);
    this.settingsService.sendTestDigest().subscribe({
      next: results => {
        this.testResults.set(results);
        this.testing.set(false);
      },
      error: () => this.testing.set(false),
    });
  }
}
