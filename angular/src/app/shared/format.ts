import { LocalizationService } from '@abp/ng.core';
import { Pipe, PipeTransform, inject } from '@angular/core';

/** The UI culture as a BCP 47 tag the Intl APIs understand ("ar-EG" when the UI is Arabic). */
export function intlLocale(localization: LocalizationService): string {
  return localization.currentLang?.startsWith('ar') ? 'ar-EG' : 'en-EG';
}

export function isArabic(localization: LocalizationService): boolean {
  return !!localization.currentLang?.startsWith('ar');
}

/** "450,000 EGP" / "٤٥٠٬٠٠٠ ج.م.". Null stays null so the caller can show the raw text instead. */
@Pipe({ name: 'egp', pure: false })
export class EgpPipe implements PipeTransform {
  private localization = inject(LocalizationService);

  transform(value: number | null | undefined): string | null {
    if (value === null || value === undefined) {
      return null;
    }

    return new Intl.NumberFormat(intlLocale(this.localization), {
      style: 'currency',
      currency: 'EGP',
      maximumFractionDigits: 0,
    }).format(value);
  }
}

/** Plain grouped number: "120,000". */
@Pipe({ name: 'num', pure: false })
export class NumPipe implements PipeTransform {
  private localization = inject(LocalizationService);

  transform(value: number | null | undefined): string | null {
    if (value === null || value === undefined) {
      return null;
    }

    return new Intl.NumberFormat(intlLocale(this.localization), { maximumFractionDigits: 0 }).format(value);
  }
}

/** A date in the UI culture, Cairo time. */
@Pipe({ name: 'cairoDate', pure: false })
export class CairoDatePipe implements PipeTransform {
  private localization = inject(LocalizationService);

  transform(value: string | null | undefined, withTime = false): string | null {
    if (!value) {
      return null;
    }

    return new Intl.DateTimeFormat(intlLocale(this.localization), {
      dateStyle: 'medium',
      timeStyle: withTime ? 'short' : undefined,
      timeZone: 'Africa/Cairo',
    }).format(new Date(value));
  }
}
