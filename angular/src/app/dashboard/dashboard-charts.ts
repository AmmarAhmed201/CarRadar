import { LocalizationService } from '@abp/ng.core';
import {
  ChangeDetectionStrategy,
  Component,
  Directive,
  DestroyRef,
  ElementRef,
  effect,
  inject,
  input,
  viewChild,
} from '@angular/core';
import { BarChart, LineChart } from 'echarts/charts';
import { GridComponent, TooltipComponent } from 'echarts/components';
import * as echarts from 'echarts/core';
import { CanvasRenderer } from 'echarts/renderers';
import { DayCountDto, PriceBandDto } from '../proxy/models';
import { intlLocale } from '../shared/format';

echarts.use([LineChart, BarChart, GridComponent, TooltipComponent, CanvasRenderer]);

/**
 * Single-series charts: one hue (categorical slot 1), no legend (the card title names the series),
 * recessive axes, hover tooltips. Colors come from CSS variables so dark mode can restep them.
 */
function chartColors(element: HTMLElement) {
  const css = getComputedStyle(element);
  const read = (name: string, fallback: string) => css.getPropertyValue(name).trim() || fallback;
  return {
    series: read('--chart-series-1', '#2a78d6'),
    text: read('--chart-text-secondary', '#52514e'),
    grid: read('--chart-grid', '#e6e5e1'),
    surface: read('--chart-surface', '#fcfcfb'),
  };
}

@Directive()
abstract class ChartBase {
  protected host = viewChild.required<ElementRef<HTMLDivElement>>('host');
  protected localization = inject(LocalizationService);
  protected chart?: echarts.ECharts;

  constructor() {
    const resize = () => this.chart?.resize();
    window.addEventListener('resize', resize);
    inject(DestroyRef).onDestroy(() => {
      window.removeEventListener('resize', resize);
      this.chart?.dispose();
    });
  }

  protected render(option: echarts.EChartsCoreOption): void {
    this.chart ??= echarts.init(this.host().nativeElement);
    this.chart.setOption(option, true);
  }

  protected get rtl(): boolean {
    return document.documentElement.dir === 'rtl';
  }
}

// The two charts need different style text: with identical inline styles in one file, `ng build` never exits.
@Component({
  selector: 'app-new-per-day-chart',
  template: `<div #host class="new-ads-chart" role="img" [attr.aria-label]="label()"></div>`,
  styles: [`.new-ads-chart { width: 100%; height: 240px; }`],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NewPerDayChartComponent extends ChartBase {
  readonly days = input.required<DayCountDto[]>();
  readonly label = input('');

  constructor() {
    super();
    effect(() => {
      const days = this.days();
      const c = chartColors(this.host().nativeElement);
      const locale = intlLocale(this.localization);
      const day = new Intl.DateTimeFormat(locale, { day: 'numeric', month: 'short' });
      const num = new Intl.NumberFormat(locale);

      this.render({
        grid: { left: 8, right: 8, top: 12, bottom: 4, containLabel: true },
        tooltip: {
          trigger: 'axis',
          axisPointer: { type: 'line', lineStyle: { color: c.text, width: 1 } },
          valueFormatter: (v: unknown) => num.format(Number(v)),
        },
        xAxis: {
          type: 'category',
          inverse: this.rtl,
          data: days.map(d => day.format(new Date(d.date))),
          axisLine: { lineStyle: { color: c.grid } },
          axisTick: { show: false },
          axisLabel: { color: c.text, hideOverlap: true },
        },
        yAxis: {
          type: 'value',
          minInterval: 1,
          position: this.rtl ? 'right' : 'left',
          splitLine: { lineStyle: { color: c.grid } },
          axisLabel: { color: c.text, formatter: (v: number) => num.format(v) },
        },
        series: [
          {
            type: 'line',
            data: days.map(d => d.count),
            showSymbol: false,
            symbolSize: 8,
            lineStyle: { width: 2, color: c.series },
            itemStyle: { color: c.series, borderColor: c.surface, borderWidth: 2 },
            emphasis: { focus: 'none' },
          },
        ],
      });
    });
  }
}

@Component({
  selector: 'app-price-bands-chart',
  template: `<div #host class="price-bands-chart" role="img" [attr.aria-label]="label()"></div>`,
  styles: [`.price-bands-chart { width: 100%; height: 240px; }`],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PriceBandsChartComponent extends ChartBase {
  readonly bands = input.required<PriceBandDto[]>();
  readonly label = input('');

  constructor() {
    super();
    effect(() => {
      const bands = this.bands();
      const c = chartColors(this.host().nativeElement);
      const locale = intlLocale(this.localization);
      const short = new Intl.NumberFormat(locale, { notation: 'compact', maximumFractionDigits: 1 });
      const num = new Intl.NumberFormat(locale);
      const name = (b: PriceBandDto) => (b.to == null ? `${short.format(b.from)}+` : `${short.format(b.from)}–${short.format(b.to)}`);

      this.render({
        grid: { left: 8, right: 8, top: 12, bottom: 4, containLabel: true },
        tooltip: {
          trigger: 'item',
          formatter: (p: { dataIndex: number; value: number }) => `${name(bands[p.dataIndex])} EGP<br/><b>${num.format(p.value)}</b>`,
        },
        xAxis: {
          type: 'category',
          inverse: this.rtl,
          data: bands.map(name),
          axisLine: { lineStyle: { color: c.grid } },
          axisTick: { show: false },
          axisLabel: { color: c.text, hideOverlap: true, interval: 'auto' },
        },
        yAxis: {
          type: 'value',
          minInterval: 1,
          position: this.rtl ? 'right' : 'left',
          splitLine: { lineStyle: { color: c.grid } },
          axisLabel: { color: c.text, formatter: (v: number) => num.format(v) },
        },
        series: [
          {
            type: 'bar',
            data: bands.map(b => b.count),
            barCategoryGap: '2px',
            itemStyle: { color: c.series, borderRadius: [4, 4, 0, 0] },
            emphasis: { itemStyle: { opacity: 0.85 } },
          },
        ],
      });
    });
  }
}
