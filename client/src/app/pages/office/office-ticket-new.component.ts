import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { ApiService } from '../../core/api.service';
import { Option, RequestSummary } from '../../core/models';
import { ToastService } from '../../core/toast.service';
import { IconComponent } from '../../shared/icon.component';

@Component({
  selector: 'app-office-ticket-new',
  imports: [RouterLink, IconComponent],
  templateUrl: './office-ticket-new.component.html',
  styleUrl: './office-ticket-new.component.scss',
})
export class OfficeTicketNewComponent implements OnInit {
  private readonly api = inject(ApiService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastService);

  readonly categories = signal<Option[]>([]);
  readonly requests = signal<RequestSummary[]>([]);
  readonly loading = signal(true);
  readonly saving = signal(false);
  readonly categoryOpen = signal(false);
  readonly categorySearch = signal('');

  readonly requestId = signal('');
  readonly category = signal('');
  readonly subject = signal('');
  readonly description = signal('');

  readonly selectedRequest = computed(() => this.requests().find((item) => item.id === this.requestId()) ?? null);

  readonly filteredCategories = computed(() => {
    const term = this.categorySearch().trim();
    if (!term) return this.categories();
    return this.categories().filter((item) => item.label.includes(term));
  });

  ngOnInit() {
    this.requestId.set(this.route.snapshot.queryParamMap.get('requestId') ?? '');
    this.api.ticketCategories().subscribe({ next: (value) => this.categories.set(value), error: () => undefined });
    this.api.officeRequests('mine', { assignee: 'all' }).subscribe({
      next: (items) => {
        this.requests.set(items);
        this.loading.set(false);
        if (!this.requestId() && items.length) {
          this.requestId.set(items[0].id);
        }
      },
      error: () => {
        this.loading.set(false);
        this.toast.error('دریافت درخواست‌ها انجام نشد.');
      },
    });
  }

  toggleCategory() {
    this.categoryOpen.update((value) => !value);
  }

  pickCategory(label: string) {
    this.category.set(label);
    this.categoryOpen.set(false);
    this.categorySearch.set('');
  }

  setCategorySearch(value: string) {
    this.categorySearch.set(value);
  }

  setRequest(value: string) {
    this.requestId.set(value);
  }

  setCategory(value: string) {
    this.category.set(value);
  }

  setSubject(value: string) {
    this.subject.set(value);
  }

  setDescription(value: string) {
    this.description.set(value);
  }

  submit() {
    if (!this.requestId()) {
      this.toast.error('انتخاب درخواست مرتبط الزامی است.');
      return;
    }
    if (!this.category()) {
      this.toast.error('انتخاب دسته‌بندی الزامی است.');
      return;
    }
    if (!this.subject().trim()) {
      this.toast.error('موضوع تیکت الزامی است.');
      return;
    }
    if (!this.description().trim()) {
      this.toast.error('توضیحات تیکت الزامی است.');
      return;
    }

    this.saving.set(true);
    this.api
      .createTicket({
        requestId: this.requestId(),
        category: this.category(),
        subject: this.subject().trim(),
        description: this.description().trim(),
      })
      .subscribe({
        next: (ticket) => {
          this.saving.set(false);
          this.toast.success('تیکت با موفقیت ثبت شد.');
          void this.router.navigate(['/office/tickets', ticket.id]);
        },
        error: (error) => {
          this.saving.set(false);
          this.toast.error(error?.error?.message ?? 'ثبت تیکت انجام نشد.');
        },
      });
  }
}
