import { AbstractControl, ValidationErrors, ValidatorFn } from '@angular/forms';

const FA_DIGITS = '۰۱۲۳۴۵۶۷۸۹';

/** ارقام فارسی/عربی را به لاتین تبدیل می‌کند. */
export function normalizeDigits(value: string | null | undefined): string {
  return (value ?? '')
    .replace(/[۰-۹]/g, (digit) => String(FA_DIGITS.indexOf(digit)))
    .replace(/[٠-٩]/g, (digit) => String('٠١٢٣٤٥٦٧٨٩'.indexOf(digit)))
    .replace(/[\s-]/g, '')
    .trim();
}

/** شماره همراه ایران: 09 + یکی از پیشوندهای 0،1،2،3،4،9 + هفت رقم. */
export function isValidIranMobile(value: string | null | undefined): boolean {
  const mobile = normalizeDigits(value);
  return /^09[0-49]\d{8}$/.test(mobile);
}

/** کد ملی ۱۰ رقمی با رقم کنترلی و رد کدهای تکراری. */
export function isValidNationalCode(value: string | null | undefined): boolean {
  const code = normalizeDigits(value);
  if (!/^\d{10}$/.test(code) || /^(\d)\1{9}$/.test(code)) {
    return false;
  }

  let sum = 0;
  for (let i = 0; i < 9; i += 1) {
    sum += Number(code[i]) * (10 - i);
  }

  const remainder = sum % 11;
  const check = Number(code[9]);
  return remainder < 2 ? check === remainder : check === 11 - remainder;
}

/** شناسه ملی اشخاص حقوقی: ۱۱ رقم و غیرتکراری. */
export function isValidLegalId(value: string | null | undefined): boolean {
  const code = normalizeDigits(value);
  return /^\d{11}$/.test(code) && !/^(\d)\1{10}$/.test(code);
}

/** کد پستی ۱۰ رقمی و غیرتکراری. */
export function isValidPostalCode(value: string | null | undefined): boolean {
  const code = normalizeDigits(value);
  return /^\d{10}$/.test(code) && !/^(\d)\1{9}$/.test(code);
}

export const iranMobileValidator: ValidatorFn = (control: AbstractControl): ValidationErrors | null => {
  const value = control.value as string | null | undefined;
  if (!value) return null;
  return isValidIranMobile(value) ? null : { iranMobile: true };
};

export const nationalCodeValidator: ValidatorFn = (control: AbstractControl): ValidationErrors | null => {
  const value = control.value as string | null | undefined;
  if (!value) return null;
  return isValidNationalCode(value) ? null : { nationalCode: true };
};

export const postalCodeValidator: ValidatorFn = (control: AbstractControl): ValidationErrors | null => {
  const value = control.value as string | null | undefined;
  if (!value) return null;
  return isValidPostalCode(value) ? null : { postalCode: true };
};

export const legalIdValidator: ValidatorFn = (control: AbstractControl): ValidationErrors | null => {
  const value = control.value as string | null | undefined;
  if (!value) return null;
  return isValidLegalId(value) ? null : { legalId: true };
};
