import { LocalizationService } from '@abp/ng.core';
import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  effect,
  inject,
  input,
  viewChild,
} from '@angular/core';
import { LineChart } from 'echarts/charts';
import { GridComponent, TooltipComponent } from 'echarts/components';
import * as echarts from 'echarts/core';
import { CanvasRenderer } from 'echarts/renderers';
import { PriceHistoryPointDto } from '../proxy/models';
import { intlLocale } from './format';

echarts.use([LineChart, GridComponent, TooltipComponent, CanvasRenderer]);

/** A step line of every price the ad has had. Only real observations are plotted, nothing is interpolated. */
@Component({
  selector: 'app-price-chart',
  template: `<div #host class="price-chart"></div>`,
  styles: [`.price-chart { width: 100%; height: 260px; }`],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PriceChartComponent {
  readonly points = input.required<PriceHistoryPointDto[]>();

  private host = viewChild.required<ElementRef<HTMLDivElement>>('host');
  private localization = inject(LocalizationService);
  private chart?: echarts.ECharts;

  constructor() {
    const resize = () => this.chart?.resize();
    window.addEventListener('resize', resize);
    inject(DestroyRef).onDestroy(() => {
      window.removeEventListener('resize', resize);
      this.chart?.dispose();
    });

    effect(() => {
      const points = this.points();
      const element = this.host().nativeElement;
      this.chart ??= echarts.init(element);

      const locale = intlLocale(this.localization);
      const money = new Intl.NumberFormat(locale, { style: 'currency', currency: 'EGP', maximumFractionDigits: 0 });
      const day = new Intl.DateTimeFormat(locale, { dateStyle: 'medium', timeZone: 'Africa/Cairo' });
      const rtl = document.documentElement.dir === 'rtl';

      this.chart.setOption(
        {
          grid: { left: 16, right: 16, top: 16, bottom: 8, containLabel: true },
          tooltip: {
            trigger: 'axis',
            valueFormatter: (v: unknown) => money.format(Number(v)),
          },
          xAxis: {
            type: 'time',
            inverse: rtl,
            axisLabel: { formatter: (v: number) => day.format(new Date(v)), hideOverlap: true },
          },
          yAxis: {
            type: 'value',
            scale: true,
            position: rtl ? 'right' : 'left',
            axisLabel: { formatter: (v: number) => money.format(v) },
          },
          series: [
            {
              type: 'line',
              step: 'end',
              symbolSize: 8,
              data: points.map(p => [new Date(p.observedAt).getTime(), p.price]),
            },
          ],
        },
        true,
      );
    });
  }
}
