import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { environment } from '../../environments/environment';
import {
  Attachment,
  AuthResult,
  Contact,
  Dashboard,
  Lookups,
  OfficeAccount,
  OfficePerformance,
  OfficeReport,
  OfficeRequestScope,
  OfficeSummary,
  OfficeTicketDetail,
  OfficeTicketSummary,
  RequestDetail,
  RequestSummary,
  SaveContact,
  User,
} from './models';

export const API_BASE = environment.apiBase;
export const FILE_BASE = environment.fileBase;

@Injectable({ providedIn: 'root' })
export class ApiService {
  private readonly http = inject(HttpClient);

  requestCode(mobile: string) {
    return this.http.post<{ mobile: string; exists: boolean; devCode: string; expiresIn: number; message: string }>(
      `${API_BASE}/auth/request-code`,
      { mobile },
    );
  }

  verifyCode(mobile: string, code: string) {
    return this.http.post<AuthResult>(`${API_BASE}/auth/verify-code`, { mobile, code });
  }

  passwordLogin(mobile: string, password: string) {
    return this.http.post<AuthResult>(`${API_BASE}/auth/password`, { mobile, password });
  }

  me() {
    return this.http.get<User>(`${API_BASE}/auth/me`);
  }

  saveProfile(payload: {
    firstName: string;
    lastName: string;
    nationalCode?: string;
    fatherName?: string;
    gender?: string;
    birthDate?: string | null;
    address?: string;
    postalCode?: string;
    provinceId?: number | null;
    cityId?: number | null;
  }) {
    return this.http.put<User>(`${API_BASE}/auth/profile`, payload);
  }

  lookups() {
    return this.http.get<Lookups>(`${API_BASE}/lookups`);
  }

  dashboard() {
    return this.http.get<Dashboard>(`${API_BASE}/dashboard`);
  }

  requests() {
    return this.http.get<RequestSummary[]>(`${API_BASE}/requests`);
  }

  request(id: string) {
    return this.http.get<RequestDetail>(`${API_BASE}/requests/${id}`);
  }

  createRequest(payload: {
    kind: string;
    applicantType: string;
    officeCode?: string;
    powerOfAttorneyUrl?: string;
    representativeDocUrl?: string;
  }) {
    return this.http.post<RequestDetail>(`${API_BASE}/requests`, payload);
  }

  saveContacts(requestId: string, contactIds: string[]) {
    return this.http.put<RequestDetail>(`${API_BASE}/requests/${requestId}/contacts`, { contactIds });
  }

  saveContent(requestId: string, payload: { subject: string; content: string; attachmentIds: string[] }) {
    return this.http.put<RequestDetail>(`${API_BASE}/requests/${requestId}/content`, payload);
  }

  pay(requestId: string) {
    return this.http.post<RequestDetail>(`${API_BASE}/requests/${requestId}/pay`, {});
  }

  payCourtFee(requestId: string) {
    return this.http.post<RequestDetail>(`${API_BASE}/requests/${requestId}/pay-court-fee`, {});
  }

  sign(requestId: string) {
    return this.http.post<RequestDetail>(`${API_BASE}/requests/${requestId}/sign`, {});
  }

  contacts() {
    return this.http.get<Contact[]>(`${API_BASE}/contacts`);
  }

  createContact(payload: SaveContact) {
    return this.http.post<Contact>(`${API_BASE}/contacts`, payload);
  }

  updateContact(id: string, payload: SaveContact) {
    return this.http.put<Contact>(`${API_BASE}/contacts/${id}`, payload);
  }

  deleteContact(id: string) {
    return this.http.delete<void>(`${API_BASE}/contacts/${id}`);
  }

  upload(file: File) {
    const data = new FormData();
    data.append('file', file);
    return this.http.post<Attachment>(`${API_BASE}/uploads`, data);
  }

  cartable() {
    return this.http.get<RequestSummary[]>(`${API_BASE}/cartable`);
  }

  review(requestId: string, approve: boolean, note?: string) {
    return this.http.post<RequestDetail>(`${API_BASE}/cartable/${requestId}/review`, { approve, note });
  }

  resubmit(requestId: string) {
    return this.http.post<RequestDetail>(`${API_BASE}/requests/${requestId}/resubmit`, {});
  }

  officeSummary() {
    return this.http.get<OfficeSummary>(`${API_BASE}/office/summary`);
  }

  officeRequests(
    scope: OfficeRequestScope = 'mine',
    params: { search?: string; kind?: string; status?: string; assignee?: string } = {},
  ) {
    const query = new URLSearchParams({ scope, ...this.clean(params) });
    return this.http.get<RequestSummary[]>(`${API_BASE}/office/requests?${query}`);
  }

  officeRequest(id: string) {
    return this.http.get<RequestDetail>(`${API_BASE}/office/requests/${id}`);
  }

  claimRequest(id: string) {
    return this.http.post<RequestDetail>(`${API_BASE}/office/requests/${id}/claim`, {});
  }

  requestRevision(id: string, note: string) {
    return this.http.post<RequestDetail>(`${API_BASE}/office/requests/${id}/revision`, { note });
  }

  rejectRequest(id: string, note?: string) {
    return this.http.post<RequestDetail>(`${API_BASE}/office/requests/${id}/reject`, { note });
  }

  confirmPayment(id: string) {
    return this.http.post<RequestDetail>(`${API_BASE}/office/requests/${id}/confirm-payment`, {});
  }

  archiveRequest(id: string) {
    return this.http.post<RequestDetail>(`${API_BASE}/office/requests/${id}/archive`, {});
  }

  ticketCategories() {
    return this.http.get<{ value: string; label: string }[]>(`${API_BASE}/office/tickets/categories`);
  }

  officeTickets(params: { search?: string; status?: string; category?: string } = {}) {
    const query = new URLSearchParams(this.clean(params));
    return this.http.get<OfficeTicketSummary[]>(`${API_BASE}/office/tickets?${query}`);
  }

  officeTicketsByRequest(requestId: string) {
    return this.http.get<OfficeTicketSummary[]>(`${API_BASE}/office/tickets/by-request/${requestId}`);
  }

  officeTicket(id: string) {
    return this.http.get<OfficeTicketDetail>(`${API_BASE}/office/tickets/${id}`);
  }

  createTicket(payload: { requestId: string; category: string; subject: string; description: string }) {
    return this.http.post<OfficeTicketDetail>(`${API_BASE}/office/tickets`, payload);
  }

  sendTicketMessage(id: string, body: string) {
    return this.http.post<OfficeTicketDetail>(`${API_BASE}/office/tickets/${id}/messages`, { body });
  }

  startTicket(id: string) {
    return this.http.post<OfficeTicketDetail>(`${API_BASE}/office/tickets/${id}/start`, {});
  }

  closeTicket(id: string, reason?: string) {
    return this.http.post<OfficeTicketDetail>(`${API_BASE}/office/tickets/${id}/close`, { reason });
  }

  officeReport() {
    return this.http.get<OfficeReport>(`${API_BASE}/office/reports`);
  }

  officePerformance() {
    return this.http.get<OfficePerformance>(`${API_BASE}/office/performance`);
  }

  officeAccount() {
    return this.http.get<OfficeAccount>(`${API_BASE}/office/account`);
  }

  private clean(params: Record<string, string | undefined>) {
    const output: Record<string, string> = {};
    for (const [key, value] of Object.entries(params)) {
      if (value !== undefined && value !== null && value !== '') output[key] = value;
    }
    return output;
  }

  fileUrl(url?: string | null) {
    if (!url) return '';
    return url.startsWith('http') ? url : `${FILE_BASE}${url}`;
  }
}
