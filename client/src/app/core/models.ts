export type RequestKind = 'Ekharnameh' | 'Dadkhast' | 'Shekvaieh' | 'Layeh';
export type ApplicantType = 'Self' | 'Lawyer' | 'Representative';
export type ContactKind = 'IranianNatural' | 'ForeignNatural' | 'IranianLegal';
export type RequestStatus =
  | 'Draft'
  | 'AwaitingPayment'
  | 'AwaitingOffice'
  | 'AwaitingSignature'
  | 'Completed'
  | 'Rejected'
  | 'AcceptedByOffice'
  | 'NeedsRevision'
  | 'Revised'
  | 'PaymentConfirmed'
  | 'AwaitingCourtFee'
  | 'Archived';

export interface Option {
  value: string;
  label: string;
}

export interface City {
  id: number;
  name: string;
}

export interface Province {
  id: number;
  name: string;
  cities: City[];
}

export interface Subject {
  id: number;
  title: string;
}

/** موضوع خواسته که در پنل مدیریت تعریف می‌شود. */
export interface ClaimSubject {
  id: string;
  title: string;
  isFinancial: boolean;
  isProperty: boolean;
  isActive: boolean;
  sortOrder: number;
  /** اسنادی که این موضوع در آن‌ها نمایش داده می‌شود. */
  kinds: RequestKind[];
  documents: string[];
}

export interface Lookups {
  provinces: Province[];
  subjects: Subject[];
  requestKinds: Option[];
  applicantTypes: Option[];
  contactKinds: Option[];
  genders: Option[];
  claimSubjects: ClaimSubject[];
}

export interface User {
  id: string;
  mobile: string;
  firstName: string;
  lastName: string;
  fullName: string;
  nationalCode?: string;
  fatherName?: string;
  job?: string;
  gender?: string;
  birthDate?: string;
  address?: string;
  postalCode?: string;
  provinceId?: number;
  provinceName?: string;
  cityId?: number;
  cityName?: string;
  isProfileComplete: boolean;
  role: 'Citizen' | 'OfficeManager' | 'Admin';
  roleLabel: string;
  identityStatus?: 'Unverified' | 'Pending' | 'Verified' | 'Rejected';
  identityStatusLabel?: string;
}

export interface AuthResult {
  token: string;
  user: User;
  requiresProfile: boolean;
}

/** نتیجهٔ جست‌وجوی کاربر با کد ملی برای انتخاب خواهان/وکیل/نماینده. */
export interface UserLookup {
  nationalCode: string;
  found: boolean;
  verified: boolean;
  firstName?: string | null;
  lastName?: string | null;
  fullName?: string | null;
  mobile?: string | null;
  identityStatusLabel?: string | null;
}

export interface RequestCodeResult {
  mobile: string;
  exists: boolean;
  devCode: string;
  expiresIn: number;
  message: string;
  channel: 'bale' | 'demo';
}

export interface BaleStatus {
  enabled: boolean;
  linked: boolean;
  linkedAt?: string;
  botUsername?: string;
}

export interface BaleLinkCode {
  code: string;
  deepLink?: string;
  botUsername?: string;
  expiresIn: number;
}

export interface BaleStartResult {
  mode: 'otp' | 'contact';
  code?: string;
  deepLink?: string;
  expiresIn: number;
  message: string;
  botUsername?: string;
}

export interface Contact {
  id: string;
  kind: ContactKind;
  kindLabel: string;
  displayName: string;
  firstName?: string;
  lastName?: string;
  companyName?: string;
  nationalCode?: string;
  fidaCode?: string;
  registrationNumber?: string;
  registrationDate?: string;
  gender?: string;
  birthDate?: string;
  fatherName?: string;
  job?: string;
  mobile?: string;
  provinceId?: number;
  provinceName?: string;
  cityId?: number;
  cityName?: string;
  address?: string;
  createdAt: string;
}

export interface Attachment {
  id: string;
  fileName: string;
  size: number;
  url: string;
  contentType: string;
  title?: string | null;
  createdAt: string;
}

export interface RequestEvent {
  id: string;
  title: string;
  description?: string;
  actor?: string;
  createdAt: string;
}

export interface RequestSummary {
  id: string;
  trackingCode: string;
  kind: RequestKind;
  kindLabel: string;
  status: RequestStatus;
  statusLabel: string;
  currentStep: number;
  stepTitle: string;
  stepDescription: string;
  progress: number;
  subject?: string;
  contentPreview?: string;
  amount: number;
  isPaid: boolean;
  submittedAt?: string;
  createdAt: string;
  updatedAt: string;
  contactsCount: number;
  attachmentsCount: number;
  citizenName: string;
  applicantType?: ApplicantType;
  applicantTypeLabel?: string;
  dueAt?: string;
  officeName?: string;
  ticketCount: number;
  isUrgent?: boolean;
}

export interface RequestDetail {
  id: string;
  trackingCode: string;
  kind: RequestKind;
  kindLabel: string;
  kindDescription?: string;
  status: RequestStatus;
  statusLabel: string;
  currentStep: number;
  progress: number;
  subject?: string;
  content?: string;
  amount: number;
  isPaid: boolean;
  paymentMethod?: string | null;
  courtFee: number | null;
  courtFeePaymentCode?: string | null;
  applicantType: ApplicantType;
  applicantTypeLabel: string;
  officeCode?: string;
  targetOfficeId?: string | null;
  targetOfficeName?: string | null;
  dispatchMode?: 'Auto' | 'List' | 'Qr' | null;
  powerOfAttorneyUrl?: string;
  representativeDocUrl?: string;
  createdAt: string;
  updatedAt: string;
  paidAt?: string;
  submittedAt?: string;
  signedAt?: string;
  reviewNote?: string;
  citizen: User;
  contacts: Contact[];
  attachments: Attachment[];
  events: RequestEvent[];
  dueAt?: string;
  acceptedAt?: string;
  revisionNote?: string;
  isClaimed: boolean;
  officeName?: string;
  tickets: CitizenTicket[];
  caseInfo?: RequestCaseInfo;
  parties: RequestParty[];
  agents: RequestAgent[];
  claims: RequestClaim[];
  complaintSubjects: RequestComplaintSubject[];
  otherDocuments?: string;
  expertOpinionRequested: boolean;
  signatures: RequestSignature[];
  finalDocumentUrl?: string;
  finalDocumentName?: string;
  finalDocumentCode?: string;
  sakhaTrackingCode?: string;
  draftDocumentUrl?: string;
  draftDocumentName?: string;
  draftApprovedAt?: string;
  signatureCode?: string;
  signatureCodeSubmittedAt?: string;
  isUrgent?: boolean;
  returnedFromOfficeName?: string | null;
  requiredDocuments?: string[] | null;
}

export interface AdvisorMessage {
  role: 'user' | 'assistant';
  content: string;
}

export type PaymentMethod = 'Wallet' | 'Direct';

export interface WalletTransaction {
  id: string;
  amount: number;
  balanceAfter: number;
  type: string;
  typeLabel: string;
  title: string;
  referenceId?: string | null;
  createdAt: string;
}

export interface Wallet {
  balance: number;
  transactions: WalletTransaction[];
}

export interface AdvisorSessionSummary {
  id: string;
  kind?: RequestKind | null;
  kindLabel?: string | null;
  summary?: string | null;
  requestId?: string | null;
  requestTrackingCode?: string | null;
  isAnalyzed: boolean;
  createdAt: string;
  analyzedAt?: string | null;
}

export interface AdvisorSession {
  id: string;
  feeAmount: number;
  isPaid: boolean;
  paidAt?: string | null;
  isAnalyzed: boolean;
  requestId?: string | null;
  requestTrackingCode?: string | null;
  kind?: RequestKind | null;
  kindLabel?: string | null;
  summary?: string | null;
  description?: string | null;
  attachments: Attachment[];
  createdAt: string;
  analyzedAt?: string | null;
  messages?: AdvisorMessage[] | null;
  paymentMethod?: PaymentMethod | null;
}

export interface AdvisorRequiredDocument {
  title: string;
  reason?: string | null;
}

export interface AdvisorTokenUsage {
  promptTokens: number;
  completionTokens: number;
  totalTokens: number;
}

export interface AdvisorAnalysisResult {
  sessionId: string;
  requestId: string;
  trackingCode: string;
  kind: RequestKind;
  kindLabel: string;
  subject: string;
  summary: string;
  reason?: string | null;
  requiredDocuments: AdvisorRequiredDocument[];
  missingInfo: string[];
  tokenUsage?: AdvisorTokenUsage | null;
}

export interface AdvisorState {
  feeAmount: number;
  activeSession?: AdvisorSession | null;
  lastResult?: AdvisorAnalysisResult | null;
  history?: AdvisorSessionSummary[] | null;
  walletBalance?: number;
}

export interface AdvisorIntakeChatResponse {
  reply: string;
  ready: boolean;
  result?: AdvisorAnalysisResult | null;
  attachments?: Attachment[] | null;
  tokenUsage?: AdvisorTokenUsage | null;
}

export interface AdvisorChatResponse {
  reply: string;
  tokenUsage?: AdvisorTokenUsage | null;
}

export interface RequestSignature {
  id: string;
  partyId?: string;
  agentId?: string;
  signerName: string;
  signerRole: string;
  signerRoleLabel: string;
  representedNames?: string;
  sortOrder: number;
  isSigned: boolean;
  code?: string;
  signedAt?: string;
}

export type RequestPartyRoleKind = 'Defendant' | 'Witness';

export type RequestAgentRoleKind = 'Lawyer' | 'Representative' | 'Guardian';

export interface RequestAgent {
  id: string;
  role: RequestAgentRoleKind;
  roleLabel: string;
  displayName: string;
  firstName?: string;
  lastName?: string;
  job?: string;
  nationalCode?: string;
  mobile?: string;
  licenseNumber?: string;
  relation?: string;
  forAllPlaintiffs: boolean;
  plaintiffNationalCodes: string[];
  createdAt: string;
}

export type RequestPartyTypeKind = 'NaturalIranian' | 'NaturalForeign' | 'LegalIranian';

export interface RequestParty {
  id: string;
  role: string;
  roleLabel: string;
  type: RequestPartyTypeKind;
  typeLabel: string;
  displayName: string;
  firstName?: string;
  lastName?: string;
  companyName?: string;
  nationalCode?: string;
  legalId?: string;
  registrationNumber?: string;
  registrationDate?: string;
  gender?: string;
  birthDate?: string;
  fatherName?: string;
  job?: string;
  mobile?: string;
  provinceId?: number;
  provinceName?: string;
  cityId?: number;
  cityName?: string;
  address?: string;
  repFirstName?: string;
  repLastName?: string;
  repNationalCode?: string;
  repGender?: string;
  repBirthDate?: string;
  repFatherName?: string;
  repMobile?: string;
  repAddress?: string;
}

export interface RequestClaim {
  id: string;
  subject: string;
  description?: string;
  isFinancial: boolean;
  isProperty: boolean;
  costType: string;
  costTypeLabel: string;
  amount?: number;
  documents: string[];
}

export interface RequestComplaintSubject {
  id: string;
  subject: string;
  crimeDate?: string;
  provinceId?: number;
  provinceName?: string;
  cityId?: number;
  cityName?: string;
  place?: string;
  financialLoss?: number;
}

export interface RequestCaseInfo {
  lookupModeLabel?: string;
  caseNumber?: string;
  caseSubRow?: string;
  archiveNumber?: string;
  categoryLabel?: string;
  provinceId?: number;
  provinceName?: string;
  cityId?: number;
  cityName?: string;
  courtName?: string;
  policeProvinceId?: number;
  policeProvinceName?: string;
  policeCityId?: number;
  policeCityName?: string;
  policeStation?: string;
}

export interface Dashboard {
  user: User;
  activeRequest?: RequestSummary;
  requests: RequestSummary[];
  recentContacts: Contact[];
  totalRequests: number;
  completedRequests: number;
  openRequests: number;
  walletBalance: number;
}

export interface SaveContact {
  kind: ContactKind;
  firstName?: string;
  lastName?: string;
  companyName?: string;
  nationalCode?: string;
  fidaCode?: string;
  registrationNumber?: string;
  registrationDate?: string;
  gender?: string;
  birthDate?: string;
  fatherName?: string;
  job?: string;
  mobile?: string;
  provinceId?: number | null;
  cityId?: number | null;
  address?: string;
}

export type OfficeRequestScope = 'pool' | 'mine' | 'completed' | 'all';

/** دفتر قضایی فعال برای انتخاب هنگام ارسال درخواست. */
export interface OfficeOption {
  id: string;
  name: string;
  provinceName?: string | null;
  cityName?: string | null;
  mobile?: string | null;
  officeCode?: string | null;
}

export interface OfficeSummary {
  officeName: string;
  officeCode: string;
  poolCount: number;
  myCount: number;
  completedCount: number;
  ticketsCount: number;
  incomingMessages: number;
  newTickets: number;
  dueSoonCount: number;
  score: number;
  rank: number;
  level: string;
  levelHint: string;
}

export type TicketStatus = 'Open' | 'InProgress' | 'Answered' | 'Closed';

export interface TicketMessage {
  id: string;
  author: 'Citizen' | 'Office' | 'System';
  authorLabel: string;
  authorName: string;
  body: string;
  createdAt: string;
  attachments: Attachment[];
}

export interface OfficeTicketSummary {
  id: string;
  code: string;
  requestId: string;
  requestTrackingCode: string;
  requestKind: string;
  requestSubject?: string;
  citizenName: string;
  citizenMobile?: string;
  category: string;
  subject: string;
  status: TicketStatus;
  statusLabel: string;
  closeReason?: string;
  createdAt: string;
  updatedAt: string;
  closedAt?: string;
  dueAt?: string;
  operatorName: string;
  messagesCount: number;
  lastAuthor?: string;
  hasNewCitizenMessage: boolean;
}

export interface CitizenTicketAlert {
  requestId: string;
  requestTrackingCode: string;
  kindLabel: string;
  step: number;
  ticketId: string;
  ticketCode: string;
  subject: string;
  category: string;
  lastMessage: string;
  updatedAt: string;
}

export interface CitizenTicketAlerts {
  count: number;
  items: CitizenTicketAlert[];
}

export interface OfficeTicketDetail extends OfficeTicketSummary {
  description: string;
  messages: TicketMessage[];
}

export interface CitizenTicket {
  id: string;
  code: string;
  category: string;
  subject: string;
  description: string;
  status: TicketStatus;
  statusLabel: string;
  closeReason?: string;
  createdAt: string;
  updatedAt: string;
  closedAt?: string;
  dueAt?: string;
  officeName: string;
  hasNewOfficeReply: boolean;
  messages: TicketMessage[];
}

export interface CountPoint {
  label: string;
  value: number;
}

export interface OfficeReport {
  total: number;
  accepted: number;
  completed: number;
  needsRevision: number;
  averageResponseHours: number;
  byKind: CountPoint[];
  byStatus: CountPoint[];
  monthly: CountPoint[];
}

export interface PerformanceMetric {
  label: string;
  value: string;
  hint: string;
  percent: number;
}

export interface OfficePerformance {
  score: number;
  rank: number;
  level: string;
  metrics: PerformanceMetric[];
  weekly: CountPoint[];
}

export interface OfficeAccount {
  officeName: string;
  officeCode: string;
  managerName: string;
  mobile: string;
  nationalCode?: string;
  provinceName?: string;
  cityName?: string;
  address?: string;
  joinedAt: string;
  phone: string;
  email: string;
}

export interface PagedResult<T> {
  items: T[];
  total: number;
  page: number;
  pageSize: number;
}

export interface AdminDashboard {
  totalUsers: number;
  citizens: number;
  offices: number;
  admins: number;
  totalRequests: number;
  openRequests: number;
  completedRequests: number;
  rejectedRequests: number;
  paidRevenue: number;
  pendingRevenue: number;
  openTickets: number;
  totalContacts: number;
  statusBreakdown: CountPoint[];
  monthly: CountPoint[];
  recentRequests: RequestSummary[];
  recentAudit: AuditLog[];
  aiUsage?: AdminAiUsageSummary | null;
}

export interface AiUsageBreakdown {
  key: string;
  label: string;
  calls: number;
  promptTokens: number;
  completionTokens: number;
  totalTokens: number;
}

export interface AiUsageDaily {
  key: string;
  label: string;
  calls: number;
  promptTokens: number;
  completionTokens: number;
  totalTokens: number;
}

export interface AiUsageUser {
  userId?: string | null;
  name: string;
  mobile?: string | null;
  calls: number;
  totalTokens: number;
}

export interface AiUsageRecord {
  id: string;
  operation: string;
  operationLabel: string;
  model?: string | null;
  promptTokens: number;
  completionTokens: number;
  totalTokens: number;
  createdAt: string;
  userName?: string | null;
  sessionId?: string | null;
}

export interface AdminAiUsageSummary {
  year: number;
  month: number;
  monthLabel: string;
  calls: number;
  promptTokens: number;
  completionTokens: number;
  totalTokens: number;
  byOperation: AiUsageBreakdown[];
}

export interface AdminAiUsage extends AdminAiUsageSummary {
  byModel: AiUsageBreakdown[];
  daily: AiUsageDaily[];
  topUsers: AiUsageUser[];
  recent: AiUsageRecord[];
}

export interface AdminUser {
  id: string;
  mobile: string;
  firstName: string;
  lastName: string;
  fullName: string;
  nationalCode?: string;
  role: 'Citizen' | 'OfficeManager' | 'Admin';
  roleLabel: string;
  isProfileComplete: boolean;
  createdAt: string;
  requestsCount: number;
  lastRequestAt?: string;
}

export interface AdminOffice {
  id: string;
  managerName: string;
  mobile: string;
  nationalCode?: string;
  officeCode?: string | null;
  provinceId?: number | null;
  cityId?: number | null;
  provinceName?: string;
  cityName?: string;
  address?: string;
  createdAt: string;
  requestsCount: number;
  activeRequests: number;
  completedRequests: number;
  openTickets: number;
  completionRate: number;
  lastActivityAt?: string;
}

export interface AuditLog {
  id: string;
  actorId: string;
  actorName: string;
  action: string;
  entityType: string;
  entityId: string;
  details?: string;
  createdAt: string;
}

export interface AdminBadges {
  openRequests: number;
  openTickets: number;
  offices: number;
  users: number;
}

export interface SaveCaseInfo {
  lookupMode?: string | null;
  caseNumber?: string | null;
  caseSubRow?: string | null;
  archiveNumber?: string | null;
  category?: string | null;
  provinceId?: number | null;
  cityId?: number | null;
  courtName?: string | null;
  policeProvinceId?: number | null;
  policeCityId?: number | null;
  policeStation?: string | null;
}

export interface SaveParty {
  role: string;
  type: string;
  firstName?: string | null;
  lastName?: string | null;
  companyName?: string | null;
  nationalCode?: string | null;
  legalId?: string | null;
  registrationNumber?: string | null;
  registrationDate?: string | null;
  gender?: string | null;
  birthDate?: string | null;
  fatherName?: string | null;
  job?: string | null;
  mobile?: string | null;
  provinceId?: number | null;
  cityId?: number | null;
  address?: string | null;
  repFirstName?: string | null;
  repLastName?: string | null;
  repNationalCode?: string | null;
  repGender?: string | null;
  repBirthDate?: string | null;
  repFatherName?: string | null;
  repMobile?: string | null;
  repAddress?: string | null;
}

export interface SaveClaim {
  subject: string;
  description?: string | null;
  isFinancial: boolean;
  isProperty: boolean;
  costType: string;
  amount?: number | null;
  documents?: string[] | null;
}

export interface SaveComplaintSubject {
  subject: string;
  crimeDate?: string | null;
  provinceId?: number | null;
  cityId?: number | null;
  place?: string | null;
  financialLoss?: number | null;
}

export interface SaveRequestDetails {
  caseInfo?: SaveCaseInfo | null;
  parties?: SaveParty[] | null;
  agents?: SaveAgent[] | null;
  claims?: SaveClaim[] | null;
  complaintSubjects?: SaveComplaintSubject[] | null;
}

export interface SaveAgent {
  role: string;
  firstName?: string | null;
  lastName?: string | null;
  job?: string | null;
  nationalCode?: string | null;
  mobile?: string | null;
  licenseNumber?: string | null;
  relation?: string | null;
  forAllPlaintiffs: boolean;
  plaintiffNationalCodes?: string[];
}

export interface VerificationStatus {
  status: 'Unverified' | 'Pending' | 'Verified' | 'Rejected';
  statusLabel: string;
  score?: number | null;
  submittedAt?: string | null;
  reviewedAt?: string | null;
  note?: string | null;
  canSubmit: boolean;
}

export interface VerificationSubmitResult {
  id: string;
  status: string;
  statusLabel: string;
}

export interface AdminVerification {
  id: string;
  userId: string;
  userName: string;
  mobile: string;
  nationalCode?: string | null;
  status: 'Pending' | 'Verified' | 'Rejected';
  statusLabel: string;
  score?: number | null;
  cardUrl: string;
  selfieUrl: string;
  createdAt: string;
  reviewedAt?: string | null;
  reviewerName?: string | null;
  note?: string | null;
}
