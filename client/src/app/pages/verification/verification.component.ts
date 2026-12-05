import { Component, OnDestroy, OnInit, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ApiService } from '../../core/api.service';
import { AuthService } from '../../core/auth.service';
import { CardFace, FaceService } from '../../core/face.service';
import { canvasToBlob, fitCanvas, loadImage } from '../../core/image-utils';
import { VerificationStatus } from '../../core/models';
import { ToastService } from '../../core/toast.service';
import { CapturedFace, FaceCameraComponent } from '../../shared/face-camera.component';
import { IconComponent } from '../../shared/icon.component';
import { JalaliPipe } from '../../shared/pipes';

@Component({
  selector: 'app-verification',
  imports: [RouterLink, IconComponent, FaceCameraComponent, JalaliPipe],
  templateUrl: './verification.component.html',
  styleUrl: './verification.component.scss',
})
export class VerificationComponent implements OnInit, OnDestroy {
  private readonly api = inject(ApiService);
  private readonly face = inject(FaceService);
  private readonly toast = inject(ToastService);
  readonly auth = inject(AuthService);

  readonly status = signal<VerificationStatus | null>(null);
  readonly loading = signal(true);
  readonly step = signal(1);

  readonly cardBlob = signal<Blob | null>(null);
  readonly cardPreview = signal<string | null>(null);
  readonly cardFace = signal<CardFace | null>(null);
  readonly cardBusy = signal(false);
  readonly cardError = signal<string | null>(null);

  readonly captured = signal<CapturedFace | null>(null);
  readonly selfiePreview = signal<string | null>(null);
  readonly score = signal<number | null>(null);
  readonly matched = signal(false);
  readonly submitting = signal(false);
  readonly submitted = signal(false);

  readonly scorePercent = computed(() => {
    const value = this.score();
    return value === null ? 0 : Math.round(value * 100);
  });

  ngOnInit(): void {
    this.load();
  }

  ngOnDestroy(): void {
    this.revoke(this.cardPreview());
    this.revoke(this.selfiePreview());
  }

  load(): void {
    this.loading.set(true);
    this.api.verificationStatus().subscribe({
      next: (status) => {
        this.status.set(status);
        this.loading.set(false);
      },
      error: () => {
        this.loading.set(false);
        this.toast.error('دریافت وضعیت تأیید هویت انجام نشد.');
      },
    });
  }

  async onCardSelected(event: Event): Promise<void> {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = '';
    if (!file) {
      return;
    }

    if (file.size > 5 * 1024 * 1024) {
      this.cardError.set('حجم تصویر باید کمتر از ۵ مگابایت باشد.');
      return;
    }

    this.cardBusy.set(true);
    this.cardError.set(null);

    try {
      const source = await loadImage(file);
      const canvas = fitCanvas(source, 1600);
      const detected = await this.face.detectCard(canvas);

      if (!detected) {
        this.cardError.set(
          'چهره‌ای در تصویر کارت ملی پیدا نشد. تصویر واضح‌تر و بدون بازتاب نور انتخاب کنید.',
        );
        return;
      }

      const blob = await canvasToBlob(canvas, 0.86);
      this.revoke(this.cardPreview());
      this.cardBlob.set(blob);
      this.cardPreview.set(URL.createObjectURL(blob));
      this.cardFace.set(detected);
      this.step.set(2);
    } catch {
      this.cardError.set('خواندن تصویر ممکن نشد. فایل دیگری انتخاب کنید.');
    } finally {
      this.cardBusy.set(false);
    }
  }

  onCaptured(result: CapturedFace): void {
    this.captured.set(result);
    this.revoke(this.selfiePreview());
    this.selfiePreview.set(URL.createObjectURL(result.selfie));

    const card = this.cardFace();
    if (card) {
      const distance = this.face.distance(card.descriptor, result.descriptor);
      this.score.set(Math.max(0, Math.min(1, 1 - distance)));
      this.matched.set(distance <= 0.6);
    }

    this.step.set(3);
  }

  retryCamera(): void {
    this.captured.set(null);
    this.revoke(this.selfiePreview());
    this.selfiePreview.set(null);
    this.score.set(null);
    this.matched.set(false);
    this.step.set(2);
  }

  resetCard(): void {
    this.revoke(this.cardPreview());
    this.cardBlob.set(null);
    this.cardPreview.set(null);
    this.cardFace.set(null);
    this.cardError.set(null);
    this.step.set(1);
  }

  submit(): void {
    const card = this.cardBlob();
    const captured = this.captured();
    if (!card || !captured) {
      this.toast.error('تصویر کارت ملی و تصویر چهره الزامی است.');
      return;
    }

    const form = new FormData();
    form.append('card', card, 'national-card.jpg');
    form.append('selfie', captured.selfie, 'selfie.jpg');
    form.append('score', String(this.score() ?? 0));
    form.append('liveness', JSON.stringify(captured.liveness));

    this.submitting.set(true);
    this.api.submitVerification(form).subscribe({
      next: () => {
        this.submitting.set(false);
        this.submitted.set(true);
        this.status.set({
          status: 'Pending',
          statusLabel: 'در انتظار بررسی',
          score: this.score(),
          submittedAt: new Date().toISOString(),
          reviewedAt: null,
          note: null,
          canSubmit: false,
        });
        this.auth.loadMe().subscribe({ error: () => undefined });
        this.toast.success('درخواست تأیید هویت ثبت شد و در انتظار بررسی است.');
      },
      error: (error) => {
        this.submitting.set(false);
        const message = error?.error?.message ?? 'ارسال درخواست تأیید هویت انجام نشد.';
        this.toast.error(message);
      },
    });
  }

  private revoke(url: string | null): void {
    if (url) {
      URL.revokeObjectURL(url);
    }
  }
}
