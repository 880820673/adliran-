import { RequestKind, RequestStatus } from './models';

export interface KindMeta {
  kind: RequestKind;
  title: string;
  icon: string;
  tone: 'blue' | 'orange' | 'green' | 'violet';
  description: string;
}

export const REQUEST_KINDS: KindMeta[] = [
  {
    kind: 'Dadkhast',
    title: 'دادخواست',
    icon: 'clipboard',
    tone: 'blue',
    description:
      'درخواست رسمی طرح دعوای حقوقی در مراجع قضایی که به‌منظور مطالبه حق، اجرای تعهدات، جبران خسارت یا رسیدگی به اختلافات حقوقی تنظیم می‌شود. دادخواست شامل اطلاعات طرفین دعوا، خواسته، دلایل و مستندات بوده و آغازگر رسیدگی در پرونده‌های حقوقی است.',
  },
  {
    kind: 'Shekvaieh',
    title: 'شکواییه',
    icon: 'alert-triangle',
    tone: 'orange',
    description:
      'درخواست رسمی برای اعلام وقوع جرم و آغاز رسیدگی کیفری توسط مراجع قضایی یا دادسرا. شکواییه شامل مشخصات شاکی، مشتکی‌عنه، موضوع شکایت، مطلعین و گواهان، شرح واقعه و مستندات مرتبط بوده و مبنای شروع فرآیند تعقیب کیفری قرار می‌گیرد.',
  },
  {
    kind: 'Layeh',
    title: 'لایحه',
    icon: 'pen',
    tone: 'green',
    description:
      'متن حقوقی که برای ارائه توضیحات، دفاعیات، پاسخ به ادعاهای طرف مقابل یا تکمیل مستندات پرونده به مرجع قضایی تنظیم و ارسال می‌شود. لایحه به اشخاص کمک می‌کند استدلال‌ها، دلایل و مستندات خود را به‌صورت مکتوب و رسمی در روند رسیدگی مطرح کنند.',
  },
  {
    kind: 'Ekharnameh',
    title: 'اظهارنامه',
    icon: 'file-text',
    tone: 'violet',
    description:
      'سند رسمی برای اعلام، مطالبه، اخطار یا اطلاع‌رسانی یک موضوع حقوقی به شخص حقیقی یا حقوقی دیگر پیش از طرح دعوا در جریان روابط حقوقی. اظهارنامه ابزاری قانونی برای ثبت و ابلاغ درخواست‌ها، تعهدات یا مطالبات به‌صورت مستند و قابل استناد است.',
  },
];

export const KIND_DESCRIPTION: Record<RequestKind, string> = REQUEST_KINDS.reduce(
  (acc, item) => ({ ...acc, [item.kind]: item.description }),
  {} as Record<RequestKind, string>,
);

export const KIND_LABEL: Record<RequestKind, string> = {
  Ekharnameh: 'اظهارنامه',
  Dadkhast: 'دادخواست',
  Shekvaieh: 'شکواییه',
  Layeh: 'لایحه',
};

export function kindMeta(kind: string): KindMeta {
  return REQUEST_KINDS.find((item) => item.kind === kind) ?? REQUEST_KINDS[3];
}

export function statusClass(status: RequestStatus | string): string {
  switch (status) {
    case 'Completed':
    case 'PaymentConfirmed':
      return 'chip--success';
    case 'Rejected':
      return 'chip--danger';
    case 'NeedsRevision':
    case 'Draft':
    case 'AwaitingPayment':
      return 'chip--warning';
    case 'AwaitingOffice':
    case 'AcceptedByOffice':
    case 'Revised':
    case 'AwaitingSignature':
      return 'chip--info';
    case 'Archived':
    default:
      return 'chip--neutral';
  }
}

export function canContinue(status: RequestStatus | string): boolean {
  return status === 'Draft' || status === 'AwaitingPayment' || status === 'NeedsRevision';
}

export function wizardPath(request: { id: string; status: string; currentStep: number }): string {
  if (request.status === 'NeedsRevision') {
    return `/requests/${request.id}/wizard/2`;
  }
  if (request.status === 'Draft') {
    if (request.currentStep >= 4) return `/requests/${request.id}`;
    const step = request.currentStep === 3 ? 3 : 2;
    return `/requests/${request.id}/wizard/${step}`;
  }
  return `/requests/${request.id}`;
}
