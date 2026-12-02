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

export interface Lookups {
  provinces: Province[];
  subjects: Subject[];
  requestKinds: Option[];
  applicantTypes: Option[];
  contactKinds: Option[];
  genders: Option[];
}

export interface User {
  id: string;
  mobile: string;
  firstName: string;
  lastName: string;
  fullName: string;
  nationalCode?: string;
  fatherName?: string;
  gender?: string;
  birthDate?: string;
  address?: string;
  postalCode?: string;
  provinceId?: number;
  provinceName?: string;
  cityId?: number;
  cityName?: string;
  isProfileComplete: boolean;
  role: 'Citizen' | 'OfficeManager';
  roleLabel: string;
}

export interface AuthResult {
  token: string;
  user: User;
  requiresProfile: boolean;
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
  courtFee: number;
  applicantType: ApplicantType;
  applicantTypeLabel: string;
  officeCode?: string;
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
  mobile?: string;
  provinceId?: number | null;
  cityId?: number | null;
  address?: string;
}

export type OfficeRequestScope = 'pool' | 'mine' | 'completed' | 'all';

export interface OfficeSummary {
  officeName: string;
  officeCode: string;
  poolCount: number;
  myCount: number;
  completedCount: number;
  ticketsCount: number;
  incomingMessages: number;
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
}

export interface OfficeTicketDetail extends OfficeTicketSummary {
  description: string;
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
