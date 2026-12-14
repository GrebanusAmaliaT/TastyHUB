import { Pipe, PipeTransform } from '@angular/core';
import { formatNumber } from '@angular/common';
import { plural } from '../core/format';

/**
 * Număr + substantiv acordat corect în română, cu separator de mii:
 * {{ 1 | count:'punct':'puncte' }} → „1 punct”, 15 → „15 puncte”, 1200 → „1.200 de puncte”.
 */
@Pipe({ name: 'count' })
export class CountPipe implements PipeTransform {
  transform(n: number | null | undefined, one: string, many: string): string {
    if (n == null) return '';
    return plural(n, one, many).replace(/^\d+/, formatNumber(n, 'ro', '1.0-0'));
  }
}
