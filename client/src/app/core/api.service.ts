import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { environment } from '../../environments/environment';
import {
  AdminAiUsage,
  AdminBadges,
  AdminDashboard,
  AdminOffice,
  AdminUser,
  AdvisorAnalysisResult,
  AdvisorChatResponse,
  AdvisorIntakeChatResponse,
  AdvisorSession,
  AdvisorState,
  Attachment,
  AuditLog,
  AuthResult,
  BaleLinkCode,
  BaleStartResult,
  BaleStatus,
  CitizenTicketAlerts,
  ClaimSubject,
  Contact,
  Dashboard,
  Lookups,
  OfficeAccount,
  OfficeOption,
  OfficePerformance,
  OfficeReport,
  OfficeRequestScope,
  OfficeSummary,
  OfficeTicketDetail,
  OfficeTicketSummary,
  PagedResult,
  PaymentMethod,
  RequestCodeResult,
  RequestDetail,
  RequestSummary,
  SaveCaseInfo,
  SaveClaim,
  SaveComplaintSubject,
  SaveContact,
  SaveParty,
  SaveRequestDetails,
  User,
  UserLookup,
  VerificationStatus,
  VerificationSubmitResult,
  AdminVerification,
  Wallet,
} from './models';

export const API_BASE = environment.apiBase;
export const FILE_BASE = environment.fileBase;

@Injectable({ providedIn: 'root' })
export class ApiService {
  private readonly http = inject(HttpClient);

  requestCode(mobile: string) {
    return this.http.post<RequestCodeResult>(`${API_BASE}/auth/request-code`, { mobile });
  }

  baleLoginStart(mobile: string) {
    return this.http.post<BaleStartResult>(`${API_BASE}/auth/bale/start`, { mobile });
  }

  baleStatus() {
    return this.http.get<BaleStatus>(`${API_BASE}/bale/status`);
  }

  baleLinkCode() {
    return this.http.post<BaleLinkCode>(`${API_BASE}/bale/link-code`, {});
  }

  baleUnlink() {
    return this.http.post<{ linked: boolean }>(`${API_BASE}/bale/unlink`, {});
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

  lookupUser(nationalCode: string) {
    return this.http.get<UserLookup>(`${API_BASE}/users/lookup`, { params: { nationalCode } });
  }

  saveProfile(payload: {
    firstName: string;
    lastName: string;
    nationalCode?: string;
    fatherName?: string;
    job?: string;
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

  requestDocumentPdf(id: string) {
    return this.http.get(`${API_BASE}/requests/${id}/document.pdf`, { responseType: 'blob' });
  }

  createRequest(payload: {
    kind: string;
    applicantType: string;
    officeCode?: string;
    powerOfAttorneyUrl?: string;
    representativeDocUrl?: string;
    otherDocuments?: string;
    expertOpinionRequested?: boolean;
  }) {
    return this.http.post<RequestDetail>(`${API_BASE}/requests`, payload);
  }

  saveContacts(requestId: string, contactIds: string[]) {
    return this.http.put<RequestDetail>(`${API_BASE}/requests/${requestId}/contacts`, { contactIds });
  }

  saveDocuments(requestId: string, payload: { otherDocuments?: string | null; expertOpinionRequested: boolean }) {
    return this.http.put<RequestDetail>(`${API_BASE}/requests/${requestId}/documents`, payload);
  }

  saveContent(requestId: string, payload: { subject: string; content: string; attachmentIds: string[] }) {
    return this.http.put<RequestDetail>(`${API_BASE}/requests/${requestId}/content`, payload);
  }

  saveDetails(requestId: string, payload: SaveRequestDetails) {
    return this.http.put<RequestDetail>(`${API_BASE}/requests/${requestId}/details`, payload);
  }

  saveClaims(requestId: string, claims: SaveClaim[]) {
    return this.http.put<RequestDetail>(`${API_BASE}/requests/${requestId}/claims`, { claims });
  }

  advisorChat(messages: { role: 'user' | 'assistant'; content: string }[]) {
    return this.http.post<AdvisorChatResponse>(`${API_BASE}/advisor/chat`, { messages });
  }

  advisorState() {
    return this.http.get<AdvisorState>(`${API_BASE}/advisor/state`);
  }

  advisorPay(paymentMethod: PaymentMethod = 'Direct') {
    return this.http.post<AdvisorSession>(`${API_BASE}/advisor/pay`, { paymentMethod });
  }

  advisorReopen(sessionId: string) {
    return this.http.post<AdvisorSession>(`${API_BASE}/advisor/sessions/${sessionId}/reopen`, {});
  }

  advisorSaveDraft(sessionId: string, payload: { description?: string | null; attachmentIds: string[] }) {
    return this.http.put<AdvisorSession>(`${API_BASE}/advisor/sessions/${sessionId}/draft`, payload);
  }

  advisorAnalyze(payload: { sessionId: string; description?: string | null; attachmentIds: string[] }) {
    return this.http.post<AdvisorAnalysisResult>(`${API_BASE}/advisor/analyze`, payload);
  }

  advisorSessionChat(
    sessionId: string,
    payload: { message?: string | null; attachmentIds: string[]; forceAnalyze?: boolean },
  ) {
    return this.http.post<AdvisorIntakeChatResponse>(
      `${API_BASE}/advisor/sessions/${sessionId}/chat`,
      payload,
    );
  }

  pay(
    requestId: string,
    payload?: {
      dispatchMode?: 'Auto' | 'List' | 'Qr';
      officeId?: string | null;
      isUrgent?: boolean;
      paymentMethod?: PaymentMethod;
    },
  ) {
    return this.http.post<RequestDetail>(`${API_BASE}/requests/${requestId}/pay`, payload ?? {});
  }

  wallet() {
    return this.http.get<Wallet>(`${API_BASE}/wallet`);
  }

  walletTopUp(amount: number) {
    return this.http.post<Wallet>(`${API_BASE}/wallet/top-up`, { amount });
  }

  activeOffices() {
    return this.http.get<OfficeOption[]>(`${API_BASE}/offices/active`);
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

  upload(file: File, title?: string) {
    const data = new FormData();
    data.append('file', file);
    if (title?.trim()) data.append('title', title.trim());
    return this.http.post<Attachment>(`${API_BASE}/uploads`, data);
  }

  updateAttachmentTitle(id: string, title: string | null) {
    return this.http.put<Attachment>(`${API_BASE}/attachments/${id}/title`, { title });
  }

  verificationStatus() {
    return this.http.get<VerificationStatus>(`${API_BASE}/verification/me`);
  }

  submitVerification(data: FormData) {
    return this.http.post<VerificationSubmitResult>(`${API_BASE}/verification/submit`, data);
  }

  verificationFile(url: string) {
    const absolute = url.startsWith('/api') ? `${FILE_BASE}${url}` : url;
    return this.http.get(absolute, { responseType: 'blob' });
  }

  adminVerifications(params: { status?: string; page?: number; pageSize?: number } = {}) {
    const query = new URLSearchParams();
    if (params.status) query.set('status', params.status);
    query.set('page', String(params.page ?? 1));
    query.set('pageSize', String(params.pageSize ?? 20));
    return this.http.get<PagedResult<AdminVerification>>(`${API_BASE}/admin/verifications?${query}`);
  }

  adminVerification(id: string) {
    return this.http.get<AdminVerification>(`${API_BASE}/admin/verifications/${id}`);
  }

  adminVerificationDecision(id: string, approve: boolean, note?: string) {
    return this.http.post<AdminVerification>(`${API_BASE}/admin/verifications/${id}/decision`, { approve, note });
  }

  cartable() {
    return this.http.get<RequestSummary[]>(`${API_BASE}/cartable`);
  }

  review(
    requestId: string,
    approve: boolean,
    note?: string,
    sakha?: {
      sakhaTrackingCode?: string | null;
      courtFeePaymentCode?: string | null;
      draftDocumentUrl?: string | null;
      draftDocumentName?: string | null;
      draftAttachmentId?: string | null;
    },
  ) {
    return this.http.post<RequestDetail>(`${API_BASE}/cartable/${requestId}/review`, {
      approve,
      note,
      ...sakha,
    });
  }

  resubmit(requestId: string) {
    return this.http.post<RequestDetail>(`${API_BASE}/requests/${requestId}/resubmit`, {});
  }

  approveDraft(requestId: string) {
    return this.http.post<RequestDetail>(`${API_BASE}/requests/${requestId}/approve-draft`, {});
  }

  announceCourtFeePayment(requestId: string) {
    return this.http.post<RequestDetail>(`${API_BASE}/requests/${requestId}/announce-court-fee`, {});
  }

  replyToTicket(requestId: string, ticketId: string, body: string, attachmentIds: string[] = []) {
    return this.http.post<RequestDetail>(`${API_BASE}/requests/${requestId}/tickets/${ticketId}/messages`, {
      body,
      attachmentIds,
    });
  }

  createRequestTicket(
    requestId: string,
    payload: {
      category: string;
      subject: string;
      description: string;
      paymentCode?: string | null;
      attachmentIds?: string[];
    },
  ) {
    return this.http.post<RequestDetail>(`${API_BASE}/requests/${requestId}/tickets`, payload);
  }

  setCourtFeePaymentCode(id: string, code: string) {
    return this.http.post<RequestDetail>(`${API_BASE}/office/requests/${id}/court-fee-code`, { code });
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

  submitSignatureCode(id: string, code: string) {
    return this.http.post<RequestDetail>(`${API_BASE}/requests/${id}/signature-code`, { code });
  }

  confirmSignature(
    id: string,
    code: string,
    signatureId?: string,
    finalDocument?: { url: string; name: string; code: string; attachmentId?: string },
  ) {
    return this.http.post<RequestDetail>(`${API_BASE}/office/requests/${id}/confirm-signature`, {
      code,
      signatureId,
      finalDocumentUrl: finalDocument?.url ?? null,
      finalDocumentName: finalDocument?.name ?? null,
      finalDocumentCode: finalDocument?.code ?? null,
      finalDocumentAttachmentId: finalDocument?.attachmentId ?? null,
    });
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

  ticketAlerts() {
    return this.http.get<CitizenTicketAlerts>(`${API_BASE}/requests/ticket-alerts`);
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

  adminDashboard() {
    return this.http.get<AdminDashboard>(`${API_BASE}/admin/dashboard`);
  }

  adminAiUsage(params: { year?: number; month?: number } = {}) {
    const query = new URLSearchParams();
    if (params.year) query.set('year', String(params.year));
    if (params.month) query.set('month', String(params.month));
    const suffix = query.toString() ? `?${query}` : '';
    return this.http.get<AdminAiUsage>(`${API_BASE}/admin/ai-usage${suffix}`);
  }

  adminBadges() {
    return this.http.get<AdminBadges>(`${API_BASE}/admin/badges`);
  }

  adminUsers(params: { search?: string; role?: string; page?: number; pageSize?: number } = {}) {
    const query = new URLSearchParams(
      this.clean({
        search: params.search,
        role: params.role,
        page: String(params.page ?? 1),
        pageSize: String(params.pageSize ?? 20),
      }),
    );
    return this.http.get<PagedResult<AdminUser>>(`${API_BASE}/admin/users?${query}`);
  }

  adminUpdateUserRole(id: string, role: string) {
    return this.http.put<AdminUser>(`${API_BASE}/admin/users/${id}/role`, { role });
  }

  adminResetPassword(id: string, password: string) {
    return this.http.post<{ success: boolean }>(`${API_BASE}/admin/users/${id}/reset-password`, { password });
  }

  adminRequests(
    params: {
      search?: string;
      status?: string;
      kind?: string;
      paid?: string;
      page?: number;
      pageSize?: number;
    } = {},
  ) {
    const query = new URLSearchParams(
      this.clean({
        search: params.search,
        status: params.status,
        kind: params.kind,
        paid: params.paid,
        page: String(params.page ?? 1),
        pageSize: String(params.pageSize ?? 20),
      }),
    );
    return this.http.get<PagedResult<RequestSummary>>(`${API_BASE}/admin/requests?${query}`);
  }

  adminRequest(id: string) {
    return this.http.get<RequestDetail>(`${API_BASE}/admin/requests/${id}`);
  }

  adminSetRequestStatus(id: string, status: string, note?: string) {
    return this.http.post<RequestDetail>(`${API_BASE}/admin/requests/${id}/status`, { status, note });
  }

  adminOffices(search?: string) {
    const query = new URLSearchParams(this.clean({ search }));
    return this.http.get<AdminOffice[]>(`${API_BASE}/admin/offices?${query}`);
  }

  adminUpdateOffice(
    id: string,
    payload: {
      firstName: string;
      lastName: string;
      mobile: string;
      nationalCode?: string;
      address?: string;
      provinceId?: number | null;
      cityId?: number | null;
      officeCode?: string | null;
    },
  ) {
    return this.http.put<AdminOffice>(`${API_BASE}/admin/offices/${id}`, payload);
  }

  adminCreateOffice(payload: {
    firstName: string;
    lastName: string;
    mobile: string;
    password: string;
    nationalCode?: string;
    address?: string;
    provinceId?: number | null;
    cityId?: number | null;
    officeCode?: string | null;
  }) {
    return this.http.post<AdminOffice>(`${API_BASE}/admin/offices`, payload);
  }

  adminClaimSubjects() {
    return this.http.get<ClaimSubject[]>(`${API_BASE}/admin/claim-subjects`);
  }

  adminCreateClaimSubject(payload: {
    title: string;
    isFinancial: boolean;
    isProperty: boolean;
    isActive: boolean;
    documents: string[];
    kinds: string[];
  }) {
    return this.http.post<ClaimSubject>(`${API_BASE}/admin/claim-subjects`, payload);
  }

  adminUpdateClaimSubject(
    id: string,
    payload: {
      title: string;
      isFinancial: boolean;
      isProperty: boolean;
      isActive: boolean;
      documents: string[];
      kinds: string[];
    },
  ) {
    return this.http.put<ClaimSubject>(`${API_BASE}/admin/claim-subjects/${id}`, payload);
  }

  adminDeleteClaimSubject(id: string) {
    return this.http.delete<{ success: boolean }>(`${API_BASE}/admin/claim-subjects/${id}`);
  }

  adminAudit(params: { search?: string; page?: number; pageSize?: number } = {}) {
    const query = new URLSearchParams(
      this.clean({
        search: params.search,
        page: String(params.page ?? 1),
        pageSize: String(params.pageSize ?? 20),
      }),
    );
    return this.http.get<PagedResult<AuditLog>>(`${API_BASE}/admin/audit?${query}`);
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
