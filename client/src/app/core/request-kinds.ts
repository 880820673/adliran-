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
    title: 'شکوائیه',
    icon: 'alert-triangle',
    tone: 'orange',
    description:
      'درخواست رسمی برای اعلام وقوع جرم و آغاز رسیدگی کیفری توسط مراجع قضایی یا دادسرا. شکوائیه شامل مشخصات شاکی، مشتکی‌عنه، موضوع شکایت، مطلعین و گواهان، شرح واقعه و مستندات مرتبط بوده و مبنای شروع فرآیند تعقیب کیفری قرار می‌گیرد.',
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
  Shekvaieh: 'شکوائیه',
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
    case 'AwaitingCourtFee':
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
  return (
    status === 'Draft' ||
    status === 'AwaitingPayment' ||
    status === 'NeedsRevision' ||
    status === 'AwaitingCourtFee' ||
    status === 'AwaitingSignature' ||
    status === 'PaymentConfirmed'
  );
}

export const TOTAL_STAGES = 8;

/**
 * شمارهٔ مرحله (۱ تا ۸) در مسیر ثبت سند، هم‌تراز با گام‌های ویزارد.
 */
export function stageIndex(request: { status: string; currentStep: number }): number {
  switch (request.status) {
    case 'Draft':
      if (request.currentStep >= 4) return 3;
      if (request.currentStep === 3) return 2;
      return 1;
    case 'NeedsRevision':
      return 3;
    case 'AwaitingPayment':
      return 4;
    case 'AwaitingOffice':
    case 'AcceptedByOffice':
    case 'Revised':
    case 'Rejected':
      return 5;
    case 'AwaitingCourtFee':
      return 6;
    case 'PaymentConfirmed':
    case 'AwaitingSignature':
      return 7;
    case 'Completed':
    case 'Archived':
      return 8;
    default:
      return 3;
  }
}

export function wizardPath(request: { id: string; status: string; currentStep: number }): string {
  const base = `/requests/${request.id}/wizard`;
  switch (request.status) {
    case 'Draft':
      if (request.currentStep >= 4) return `${base}/4`;
      if (request.currentStep === 3) return `${base}/3`;
      return `${base}/2`;
    case 'NeedsRevision':
      return `${base}/3`;
    case 'AwaitingPayment':
      return `${base}/5`;
    case 'AwaitingOffice':
    case 'AcceptedByOffice':
    case 'Revised':
    case 'Rejected':
      return `${base}/6`;
    case 'AwaitingCourtFee':
      return `${base}/7`;
    case 'PaymentConfirmed':
    case 'AwaitingSignature':
      return `${base}/8`;
    case 'Completed':
    case 'Archived':
      return `${base}/9`;
    default:
      return `${base}/4`;
  }
}
