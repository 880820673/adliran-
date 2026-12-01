import { Component, OnInit, inject, signal } from '@angular/core';
import { ApiService } from '../../core/api.service';
import { Contact, Lookups } from '../../core/models';
import { ToastService } from '../../core/toast.service';
import { ContactModalComponent } from '../../shared/contact-modal.component';
import { IconComponent } from '../../shared/icon.component';

@Component({
  selector: 'app-contacts',
  imports: [ContactModalComponent, IconComponent],
  templateUrl: './contacts.component.html',
  styleUrl: './contacts.component.scss',
})
export class ContactsComponent implements OnInit {
  private readonly api = inject(ApiService);
  private readonly toast = inject(ToastService);

  readonly contacts = signal<Contact[]>([]);
  readonly lookups = signal<Lookups | null>(null);
  readonly loading = signal(true);
  readonly modalOpen = signal(false);
  readonly editing = signal<Contact | null>(null);
  readonly deleteTarget = signal<Contact | null>(null);
  readonly deleting = signal(false);

  ngOnInit() {
    this.api.lookups().subscribe({ next: (lookups) => this.lookups.set(lookups) });
    this.load();
  }

  load() {
    this.loading.set(true);
    this.api.contacts().subscribe({
      next: (contacts) => {
        this.contacts.set(contacts);
        this.loading.set(false);
      },
      error: () => {
        this.loading.set(false);
        this.toast.error('دریافت مخاطبین انجام نشد.');
      },
    });
  }

  openCreate() {
    this.editing.set(null);
    this.modalOpen.set(true);
  }

  openEdit(contact: Contact) {
    this.editing.set(contact);
    this.modalOpen.set(true);
  }

  onSaved(contact: Contact) {
    this.contacts.update((items) => {
      const exists = items.some((item) => item.id === contact.id);
      return exists ? items.map((item) => (item.id === contact.id ? contact : item)) : [contact, ...items];
    });
    this.modalOpen.set(false);
  }

  confirmDelete(contact: Contact) {
    this.deleteTarget.set(contact);
  }

  remove() {
    const contact = this.deleteTarget();
    if (!contact) return;
    this.deleting.set(true);
    this.api.deleteContact(contact.id).subscribe({
      next: () => {
        this.contacts.update((items) => items.filter((item) => item.id !== contact.id));
        this.deleteTarget.set(null);
        this.deleting.set(false);
        this.toast.success('مخاطب حذف شد.');
      },
      error: (error) => {
        this.deleting.set(false);
        this.toast.error(error?.error?.message ?? 'حذف مخاطب انجام نشد.');
      },
    });
  }
}
