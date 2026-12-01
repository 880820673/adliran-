import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { ApiService } from '../../core/api.service';
import { OfficeAccount } from '../../core/models';
import { ToastService } from '../../core/toast.service';
import { IconComponent } from '../../shared/icon.component';
import { JalaliLongPipe } from '../../shared/pipes';

@Component({
  selector: 'app-office-account',
  imports: [IconComponent, JalaliLongPipe],
  templateUrl: './office-account.component.html',
  styleUrl: './office-account.component.scss',
})
export class OfficeAccountComponent implements OnInit {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);

  readonly account = signal<OfficeAccount | null>(null);
  readonly loading = signal(true);

  readonly qrCells = computed(() => {
    const cells: boolean[] = [];
    for (let y = 0; y < 21; y++) {
      for (let x = 0; x < 21; x++) {
        const finder = (x < 7 && y < 7) || (x > 13 && y < 7) || (x < 7 && y > 13);
        if (finder) {
          const lx = x > 13 ? x - 14 : x;
          const ly = y > 13 ? y - 14 : y;
          const border = lx === 0 || lx === 6 || ly === 0 || ly === 6;
          const core = lx >= 2 && lx <= 4 && ly >= 2 && ly <= 4;
          cells.push(border || core);
        } else {
          cells.push((x * 7 + y * 13 + x * y) % 7 < 3);
        }
      }
    }
    return cells;
  });

  ngOnInit() {
    this.load();
  }

  load() {
    this.loading.set(true);
    this.api.officeAccount().subscribe({
      next: (account) => {
        this.account.set(account);
        this.loading.set(false);
      },
      error: () => {
        this.loading.set(false);
        this.toast.error('دریافت اطلاعات دفتر انجام نشد.');
      },
    });
  }
}
