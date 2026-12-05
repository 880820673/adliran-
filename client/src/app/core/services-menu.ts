import { KIND_DESCRIPTION } from './request-kinds';

export type ServiceTone = 'blue' | 'orange' | 'green' | 'violet' | 'muted';

export interface ServiceItem {
  label: string;
  icon: string;
  tone: ServiceTone;
  description: string;
  path: string;
  /** خدمتی که هنوز فرم ثبت آن آماده نشده و فقط لینک به صفحهٔ «به‌زودی» دارد. */
  soon?: boolean;
}

export interface ServiceGroup {
  key: string;
  title: string;
  icon: string;
  hint: string;
  items: ServiceItem[];
}

const soon = (label: string, description: string): ServiceItem => ({
  label,
  icon: 'hourglass',
  tone: 'muted',
  description,
  path: '/coming-soon',
  soon: true,
});

/**
 * ساختار «ثبت درخواست جدید» در سایدبار و صفحهٔ انتخاب سند.
 * برای تغییر آیتم‌ها یا افزودن خدمت جدید فقط همین فایل اصلاح شود.
 */
export const SERVICE_GROUPS: ServiceGroup[] = [
  {
    key: 'civil',
    title: 'دعوای حقوقی',
    icon: 'scale',
    hint: 'دعاوی مالی، ملکی، خانوادگی و سایر اختلافات حقوقی',
    items: [
      {
        label: 'دادخواست بدوی',
        icon: 'clipboard',
        tone: 'blue',
        description: KIND_DESCRIPTION.Dadkhast,
        path: '/requests/new/dadkhast',
      },
      soon(
        'واخواهی',
        'اعتراض به رأی غیابی یا قابل واخواهی دادگاه در دعاوی حقوقی که با رعایت مهلت و تشریفات قانونی تقدیم می‌شود.',
      ),
      soon(
        'تجدید نظر',
        'درخواست بازبینی رأی دادگاه بدوی در مرجع بالاتر (دادگاه تجدیدنظر استان) در مهلت قانونی.',
      ),
      soon('دیوان', 'طرح دعوا یا اعتراض در دیوان عالی کشور یا دیوان عدالت اداری به‌عنوان بالاترین مرجع قضایی.'),
    ],
  },
  {
    key: 'criminal',
    title: 'دعوای کیفری',
    icon: 'alert-triangle',
    hint: 'شکواییه، واخواهی و تجدیدنظر در پرونده‌های کیفری',
    items: [
      {
        label: 'شکواییه',
        icon: 'alert-triangle',
        tone: 'orange',
        description: KIND_DESCRIPTION.Shekvaieh,
        path: '/requests/new/shekvaieh',
      },
      soon('واخواهی', 'اعتراض به رأی غیابی دادگاه کیفری در مهلت قانونی.'),
      soon('تجدید نظر', 'درخواست تجدیدنظرخواهی از رأی دادگاه کیفری در مرجع بالاتر.'),
    ],
  },
];

export const SINGLE_SERVICES: ServiceItem[] = [
  {
    label: 'ارسال لایحه',
    icon: 'pen',
    tone: 'green',
    description: KIND_DESCRIPTION.Layeh,
    path: '/requests/new/layeh',
  },
  {
    label: 'اظهارنامه',
    icon: 'file-text',
    tone: 'violet',
    description: KIND_DESCRIPTION.Ekharnameh,
    path: '/requests/new/ekharnameh',
  },
];
