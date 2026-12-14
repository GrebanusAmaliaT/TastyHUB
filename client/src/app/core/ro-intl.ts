import { Injectable } from '@angular/core';
import { MatPaginatorIntl } from '@angular/material/paginator';
import { MatDatepickerIntl } from '@angular/material/datepicker';

/** Textele paginării în română (implicit Material le are în engleză: „1 – 20 of 178”, „Next page”). */
@Injectable()
export class RoPaginatorIntl extends MatPaginatorIntl {
  override itemsPerPageLabel = 'Pe pagină:';
  override nextPageLabel = 'Pagina următoare';
  override previousPageLabel = 'Pagina anterioară';
  override firstPageLabel = 'Prima pagină';
  override lastPageLabel = 'Ultima pagină';
  override getRangeLabel = (page: number, pageSize: number, length: number): string => {
    if (length === 0 || pageSize === 0) return `0 din ${length}`;
    const start = page * pageSize;
    const end = Math.min(start + pageSize, length);
    return `${start + 1} – ${end} din ${length}`;
  };
}

/** Textele calendarului (formularul de provocare) în română. */
@Injectable()
export class RoDatepickerIntl extends MatDatepickerIntl {
  override calendarLabel = 'Calendar';
  override openCalendarLabel = 'Deschide calendarul';
  override closeCalendarLabel = 'Închide calendarul';
  override prevMonthLabel = 'Luna anterioară';
  override nextMonthLabel = 'Luna următoare';
  override prevYearLabel = 'Anul anterior';
  override nextYearLabel = 'Anul următor';
  override prevMultiYearLabel = 'Cei 24 de ani anteriori';
  override nextMultiYearLabel = 'Următorii 24 de ani';
  override switchToMonthViewLabel = 'Alege data';
  override switchToMultiYearViewLabel = 'Alege luna și anul';
  override startDateLabel = 'Data de început';
  override endDateLabel = 'Data de final';
}
