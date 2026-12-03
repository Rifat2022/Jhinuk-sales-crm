import { Pipe, PipeTransform } from '@angular/core';

/** "5 min ago", "in 2 h", "3 days ago". */
@Pipe({ name: 'ago' })
export class AgoPipe implements PipeTransform {
  transform(value: string | Date | null | undefined): string {
    if (!value) return '—';
    const diff = (new Date(value).getTime() - Date.now()) / 1000;
    const abs = Math.abs(diff);
    const fmt = (n: number, unit: string) => (diff < 0 ? `${n} ${unit} ago` : `in ${n} ${unit}`);
    if (abs < 45) return 'just now';
    if (abs < 3600) return fmt(Math.round(abs / 60), 'min');
    if (abs < 86400) return fmt(Math.round(abs / 3600), 'h');
    if (abs < 86400 * 30) return fmt(Math.round(abs / 86400), abs < 86400 * 1.5 ? 'day' : 'days');
    return new Date(value).toLocaleDateString();
  }
}

/** 12500 → "12.5K". */
@Pipe({ name: 'compact' })
export class CompactPipe implements PipeTransform {
  transform(value: number | null | undefined): string {
    if (value === null || value === undefined) return '—';
    return new Intl.NumberFormat('en', { notation: 'compact', maximumFractionDigits: 1 }).format(value);
  }
}

/** Splits PascalCase enum names: "CallBackLater" → "Call back later". */
@Pipe({ name: 'words' })
export class WordsPipe implements PipeTransform {
  transform(value: string | null | undefined): string {
    if (!value) return '';
    const s = value.replace(/([a-z])([A-Z])/g, '$1 $2').toLowerCase();
    return s.charAt(0).toUpperCase() + s.slice(1);
  }
}
