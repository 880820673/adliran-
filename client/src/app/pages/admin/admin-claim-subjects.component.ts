import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { ApiService } from '../../core/api.service';
import { ClaimSubject, RequestKind } from '../../core/models';
import { KIND_LABEL } from '../../core/request-kinds';
import { ToastService } from '../../core/toast.service';
import { IconComponent } from '../../shared/icon.component';
import { FaNumberPipe } from '../../shared/pipes';

interface SubjectForm {
  title: string;
  kinds: RequestKind[];
  isFinancial: boolean;
  isProperty: boolean;
  isActive: boolean;
  documents: string[];
  documentTitle: string;
}

function emptyForm(): SubjectForm {
  return {
    title: '',
    kinds: ['Dadkhast'],
    isFinancial: true,
    isProperty: false,
    isActive: true,
    documents: [],
    documentTitle: '',
  };
}

@Component({
  selector: 'app-admin-claim-subjects',
  imports: [IconComponent, FaNumberPipe],
  templateUrl: './admin-claim-subjects.component.html',
  styleUrl: './admin-claim-subjects.component.scss',
})
export class AdminClaimSubjectsComponent implements OnInit {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);

  readonly items = signal<ClaimSubject[]>([]);
  readonly loading = signal(true);
  readonly search = signal('');

  readonly editing = signal(false);
  readonly creating = signal(false);
  readonly selected = signal<ClaimSubject | null>(null);
  readonly busy = signal(false);
  readonly deleting = signal<ClaimSubject | null>(null);

  readonly form = signal<SubjectForm>(emptyForm());

  /** نوع مالی/ملکی و منضمات اجباری فقط در دادخواست معنا دارند. */
  readonly dadkhastSettings = computed(() => this.form().kinds.includes('Dadkhast'));

  readonly kindOptions: { value: RequestKind; label: string }[] = (
    ['Dadkhast', 'Shekvaieh', 'Layeh', 'Ekharnameh'] as RequestKind[]
  ).map((value) => ({ value, label: KIND_LABEL[value] }));

  readonly filtered = computed(() => {
    const term = this.search().trim();
    if (!term) return this.items();
    return this.items().filter((item) => item.title.includes(term));
  });

  readonly page = signal(1);
  readonly pageSize = 10;

  readonly totalPages = computed(() => Math.max(1, Math.ceil(this.filtered().length / this.pageSize)));

  readonly paged = computed(() => {
    const start = (this.page() - 1) * this.pageSize;
    return this.filtered().slice(start, start + this.pageSize);
  });

  readonly rangeStart = computed(() =>
    this.filtered().length === 0 ? 0 : (this.page() - 1) * this.pageSize + 1,
  );

  readonly rangeEnd = computed(() => Math.min(this.page() * this.pageSize, this.filtered().length));

  ngOnInit() {
    this.load();
  }

  load() {
    this.loading.set(true);
    this.api.adminClaimSubjects().subscribe({
      next: (items) => {
        this.items.set(items);
        this.page.set(Math.min(this.page(), Math.max(1, Math.ceil(items.length / this.pageSize))));
        this.loading.set(false);
      },
      error: () => {
        this.loading.set(false);
        this.toast.error('دریافت موضوعات خواسته انجام نشد.');
      },
    });
  }

  onSearch(value: string) {
    this.search.set(value);
    this.page.set(1);
  }

  goPage(page: number) {
    this.page.set(Math.min(Math.max(1, page), this.totalPages()));
  }

  /** فهرست اسناد یک موضوع به‌صورت «دادخواست ، شکوائیه». */
  kindsLabel(item: ClaimSubject): string {
    return item.kinds.map((kind) => KIND_LABEL[kind] ?? kind).join(' ، ');
  }

  openCreate() {
    this.selected.set(null);
    this.form.set(emptyForm());
    this.creating.set(true);
    this.editing.set(true);
  }

  openEdit(item: ClaimSubject) {
    this.selected.set(item);
    this.form.set({
      title: item.title,
      kinds: [...item.kinds],
      isFinancial: item.isFinancial,
      isProperty: item.isProperty,
      isActive: item.isActive,
      documents: [...item.documents],
      documentTitle: '',
    });
    this.creating.set(false);
    this.editing.set(true);
  }

  closeModal() {
    this.editing.set(false);
    this.creating.set(false);
    this.selected.set(null);
    this.busy.set(false);
  }

  patch(field: 'title' | 'documentTitle', value: string) {
    this.form.update((current) => ({ ...current, [field]: value }));
  }

  toggle(field: 'isFinancial' | 'isProperty' | 'isActive') {
    this.form.update((current) => ({ ...current, [field]: !current[field] }));
  }

  toggleKind(kind: RequestKind) {
    this.form.update((current) => ({
      ...current,
      kinds: current.kinds.includes(kind)
        ? current.kinds.filter((item) => item !== kind)
        : [...current.kinds, kind],
    }));
  }

  kindLabel(kind: RequestKind): string {
    return KIND_LABEL[kind];
  }

  addDocument() {
    const title = this.form().documentTitle.trim();
    if (!title) {
      this.toast.error('عنوان منضم را وارد کنید.');
      return;
    }
    if (this.form().documents.includes(title)) {
      this.toast.error('این منضم قبلاً اضافه شده است.');
      return;
    }
    this.form.update((current) => ({
      ...current,
      documents: [...current.documents, title],
      documentTitle: '',
    }));
  }

  removeDocument(index: number) {
    this.form.update((current) => ({
      ...current,
      documents: current.documents.filter((_, i) => i !== index),
    }));
  }

  save() {
    const form = this.form();
    if (!form.title.trim()) {
      this.toast.error('عنوان موضوع خواسته را وارد کنید.');
      return;
    }
    if (!form.kinds.length) {
      this.toast.error('حداقل یکی از اسناد (دادخواست، شکوائیه، لایحه، اظهارنامه) را انتخاب کنید.');
      return;
    }

    const forDadkhast = form.kinds.includes('Dadkhast');
    const payload = {
      title: form.title.trim(),
      isFinancial: forDadkhast ? form.isFinancial : false,
      isProperty: forDadkhast ? form.isProperty : false,
      isActive: form.isActive,
      documents: forDadkhast ? form.documents : [],
      kinds: form.kinds,
    };

    this.busy.set(true);
    const request = this.creating()
      ? this.api.adminCreateClaimSubject(payload)
      : this.api.adminUpdateClaimSubject(this.selected()!.id, payload);

    request.subscribe({
      next: () => {
        this.busy.set(false);
        this.toast.success(this.creating() ? 'موضوع خواسته اضافه شد.' : 'موضوع خواسته ذخیره شد.');
        this.closeModal();
        this.load();
      },
      error: (error) => {
        this.busy.set(false);
        this.toast.error(error?.error?.message ?? 'ذخیره موضوع خواسته انجام نشد.');
      },
    });
  }

  askDelete(item: ClaimSubject) {
    this.deleting.set(item);
  }

  cancelDelete() {
    this.deleting.set(null);
  }

  remove() {
    const item = this.deleting();
    if (!item) return;

    this.busy.set(true);
    this.api.adminDeleteClaimSubject(item.id).subscribe({
      next: () => {
        this.busy.set(false);
        this.deleting.set(null);
        this.toast.success('موضوع خواسته حذف شد.');
        this.load();
      },
      error: (error) => {
        this.busy.set(false);
        this.toast.error(error?.error?.message ?? 'حذف موضوع خواسته انجام نشد.');
      },
    });
  }
}
