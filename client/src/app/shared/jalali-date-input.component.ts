import { Component, ElementRef, HostListener, OnInit, computed, forwardRef, inject, input, signal } from '@angular/core';
import { ControlValueAccessor, NG_VALUE_ACCESSOR } from '@angular/forms';
import { IconComponent } from './icon.component';
import {
  JALALI_MONTHS,
  JALALI_WEEKDAYS,
  formatJalali,
  gregorianToJalali,
  isoFromJalali,
  jalaliMonthLength,
  jalaliMonthStartColumn,
  parseIsoDate,
  todayJalali,
  toPersianDigits,
} from './jalali';

@Component({
  selector: 'app-jalali-date-input',
  imports: [IconComponent],
  templateUrl: './jalali-date-input.component.html',
  styleUrl: './jalali-date-input.component.scss',
  providers: [
    {
      provide: NG_VALUE_ACCESSOR,
      useExisting: forwardRef(() => JalaliDateInputComponent),
      multi: true,
    },
  ],
})
export class JalaliDateInputComponent implements ControlValueAccessor, OnInit {
  readonly placeholder = input('انتخاب تاریخ');
  readonly allowClear = input(true);
  /** سالی که تقویم در اولین باز شدن روی آن قرار می‌گیرد (مثلاً سال تولد). */
  readonly preferredYear = input<number | null>(null);
  readonly minYear = input<number | null>(null);
  readonly maxYear = input<number | null>(null);

  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  readonly open = signal(false);
  readonly disabled = signal(false);
  readonly selected = signal<{ jy: number; jm: number; jd: number } | null>(null);
  readonly viewYear = signal(todayJalali().jy);
  readonly viewMonth = signal(todayJalali().jm);

  readonly weekdays = JALALI_WEEKDAYS;
  readonly monthOptions = JALALI_MONTHS;

  readonly yearOptions = computed(() => {
    const max = this.maxYear() ?? todayJalali().jy;
    const min = this.minYear() ?? max - 100;
    const years: number[] = [];
    for (let year = max; year >= min; year -= 1) {
      years.push(year);
    }
    return years;
  });

  private onChange: (value: string) => void = () => undefined;
  private onTouched: () => void = () => undefined;

  readonly label = computed(() => {
    const value = this.selected();
    return value ? toPersianDigits(formatJalali(value.jy, value.jm, value.jd)) : '';
  });

  readonly monthName = computed(() => JALALI_MONTHS[this.viewMonth() - 1]);

  readonly days = computed(() => {
    const jy = this.viewYear();
    const jm = this.viewMonth();
    const start = jalaliMonthStartColumn(jy, jm);
    const length = jalaliMonthLength(jy, jm);
    const cells: (number | null)[] = [];
    for (let i = 0; i < start; i += 1) cells.push(null);
    for (let day = 1; day <= length; day += 1) cells.push(day);
    while (cells.length % 7 !== 0) cells.push(null);
    return cells;
  });

  ngOnInit(): void {
    const preferred = this.preferredYear();
    if (!this.selected() && preferred) {
      this.viewYear.set(preferred);
      this.viewMonth.set(1);
    }
  }

  setYear(event: Event): void {
    const value = Number((event.target as HTMLSelectElement).value);
    if (Number.isFinite(value)) {
      this.viewYear.set(value);
    }
  }

  setMonth(event: Event): void {
    const value = Number((event.target as HTMLSelectElement).value);
    if (value >= 1 && value <= 12) {
      this.viewMonth.set(value);
    }
  }

  writeValue(value: string | null): void {
    const parts = value ? parseIsoDate(value) : null;
    if (!parts) {
      this.selected.set(null);
      return;
    }

    const jalali = gregorianToJalali(parts.gy, parts.gm, parts.gd);
    this.selected.set(jalali);
    this.viewYear.set(jalali.jy);
    this.viewMonth.set(jalali.jm);
  }

  registerOnChange(fn: (value: string) => void): void {
    this.onChange = fn;
  }

  registerOnTouched(fn: () => void): void {
    this.onTouched = fn;
  }

  setDisabledState(isDisabled: boolean): void {
    this.disabled.set(isDisabled);
  }

  toggle(): void {
    if (this.disabled()) return;
    this.open.update((value) => !value);
    if (this.open()) this.onTouched();
  }

  close(): void {
    this.open.set(false);
  }

  changeMonth(step: number): void {
    const month = this.viewMonth() + step;
    if (month < 1) {
      this.viewMonth.set(12);
      this.viewYear.update((year) => year - 1);
    } else if (month > 12) {
      this.viewMonth.set(1);
      this.viewYear.update((year) => year + 1);
    } else {
      this.viewMonth.set(month);
    }
  }

  changeYear(step: number): void {
    this.viewYear.update((year) => year + step);
  }

  selectDay(day: number): void {
    const jy = this.viewYear();
    const jm = this.viewMonth();
    this.selected.set({ jy, jm, jd: day });
    this.onChange(isoFromJalali(jy, jm, day));
    this.onTouched();
    this.close();
  }

  goToday(): void {
    const today = todayJalali();
    this.selected.set(today);
    this.viewYear.set(today.jy);
    this.viewMonth.set(today.jm);
    this.onChange(isoFromJalali(today.jy, today.jm, today.jd));
    this.onTouched();
    this.close();
  }

  clear(): void {
    this.selected.set(null);
    this.onChange('');
    this.onTouched();
    this.close();
  }

  isSelected(day: number): boolean {
    const value = this.selected();
    return !!value && value.jy === this.viewYear() && value.jm === this.viewMonth() && value.jd === day;
  }

  isToday(day: number): boolean {
    const today = todayJalali();
    return today.jy === this.viewYear() && today.jm === this.viewMonth() && today.jd === day;
  }

  dayLabel(day: number): string {
    return toPersianDigits(String(day));
  }

  @HostListener('document:click', ['$event'])
  onDocumentClick(event: MouseEvent): void {
    if (!this.open()) return;
    if (!this.host.nativeElement.contains(event.target as Node)) this.close();
  }
}
