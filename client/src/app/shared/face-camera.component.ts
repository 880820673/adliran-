import {
  Component,
  ElementRef,
  EventEmitter,
  OnDestroy,
  Output,
  ViewChild,
  computed,
  inject,
  signal,
} from '@angular/core';
import { FaceSample, FaceService } from '../core/face.service';
import { cropFace, fitCanvas, loadImage } from '../core/image-utils';
import { IconComponent } from './icon.component';

export interface CapturedFace {
  selfie: Blob;
  descriptor: Float32Array;
  liveness: {
    side1: number;
    side2: number;
    blink: boolean;
    skipped: boolean;
  };
}

type Step = 'idle' | 'neutral' | 'side1' | 'side2' | 'blink' | 'final' | 'done';

const STEP_TIMEOUT = 16000;

@Component({
  selector: 'app-face-camera',
  imports: [IconComponent],
  templateUrl: './face-camera.component.html',
  styleUrl: './face-camera.component.scss',
})
export class FaceCameraComponent implements OnDestroy {
  @Output() captured = new EventEmitter<CapturedFace>();

  private readonly face = inject(FaceService);

  @ViewChild('video') video?: ElementRef<HTMLVideoElement>;
  @ViewChild('overlay') overlay?: ElementRef<HTMLCanvasElement>;

  readonly live = signal(false);
  readonly starting = signal(false);
  readonly fallbackBusy = signal(false);
  readonly step = signal<Step>('idle');
  readonly error = signal<string | null>(null);
  readonly timedOut = signal(false);
  readonly attempt = signal(0);
  readonly hint = signal('');

  readonly progress = computed(() => {
    switch (this.step()) {
      case 'neutral':
        return 8;
      case 'side1':
        return 35;
      case 'side2':
        return 60;
      case 'blink':
        return 82;
      case 'final':
        return 94;
      case 'done':
        return 100;
      default:
        return 0;
    }
  });

  readonly title = computed(() => {
    switch (this.step()) {
      case 'neutral':
        return 'به دوربین نگاه کنید';
      case 'side1':
        return 'سر را به یک طرف بچرخانید';
      case 'side2':
        return 'حالا به طرف دیگر بچرخانید';
      case 'blink':
        return 'یک بار پلک بزنید';
      case 'final':
        return 'به دوربین نگاه کنید';
      case 'done':
        return 'تصویر ثبت شد';
      default:
        return 'آمادهٔ شروع';
    }
  });

  private stream?: MediaStream;
  private running = false;
  private busy = false;
  private timer?: ReturnType<typeof setTimeout>;
  private deadline = 0;
  private timeouts = 0;
  private stable = 0;
  private baseline?: FaceSample;
  private side1Delta = 0;
  private blinkSeen = false;
  private frontalFrames = 0;
  private finalSince = 0;
  private capturing = false;

  async start(): Promise<void> {
    this.error.set(null);
    this.starting.set(true);

    try {
      if (!navigator.mediaDevices?.getUserMedia) {
        throw new Error('unsupported');
      }

      const stream = await navigator.mediaDevices.getUserMedia({
        video: { facingMode: 'user', width: { ideal: 1280 }, height: { ideal: 720 } },
        audio: false,
      });

      this.stream = stream;
      const video = this.video?.nativeElement;
      if (!video) {
        throw new Error('video-missing');
      }

      video.srcObject = stream;
      await video.play();

      await this.face.load();

      this.live.set(true);
      this.step.set('neutral');
      this.resetStep();
      this.running = true;
      this.loop();
    } catch {
      this.stop();
      this.error.set(
        'دسترسی به دوربین ممکن نشد. اجازهٔ دوربین را در مرورگر فعال کنید و دوباره تلاش کنید.',
      );
    } finally {
      this.starting.set(false);
    }
  }

  retryStep(): void {
    this.timedOut.set(false);
    this.timeouts = 0;
    this.resetStep();
  }

  async onFallbackSelected(event: Event): Promise<void> {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = '';
    if (!file) {
      return;
    }

    this.error.set(null);
    this.fallbackBusy.set(true);

    try {
      const source = await loadImage(file);
      const canvas = fitCanvas(source, 1280);
      const sample = await this.face.detectFace(canvas, 512, true);
      if (!sample) {
        this.error.set('چهره‌ای در تصویر پیدا نشد. عکس واضح و تمام‌رخ انتخاب کنید.');
        return;
      }

      const selfie = await cropFace(canvas, sample.box);
      this.step.set('done');
      this.captured.emit({
        selfie,
        descriptor: sample.descriptor,
        liveness: { side1: 0, side2: 0, blink: false, skipped: true },
      });
    } catch {
      this.error.set('خواندن تصویر ممکن نشد. فایل دیگری انتخاب کنید.');
    } finally {
      this.fallbackBusy.set(false);
    }
  }

  skip(): void {
    this.timedOut.set(false);
    this.step.set('final');
    this.resetStep();
    this.finalSince = Date.now();
  }

  ngOnDestroy(): void {
    this.stop();
  }

  private resetStep(): void {
    this.deadline = Date.now() + STEP_TIMEOUT;
    this.stable = 0;
    this.blinkSeen = false;
    this.frontalFrames = 0;
    if (this.step() === 'final') {
      this.finalSince = Date.now();
    }
  }

  private loop(): void {
    if (!this.running) {
      return;
    }

    this.timer = setTimeout(() => void this.tick(), 170);
  }

  private async tick(): Promise<void> {
    if (!this.running || this.busy) {
      this.loop();
      return;
    }

    const video = this.video?.nativeElement;
    if (!video || video.readyState < 2) {
      this.loop();
      return;
    }

    if (this.timedOut()) {
      this.loop();
      return;
    }

    this.busy = true;
    try {
      const sample = await this.face.detectFace(video);
      this.draw(sample);

      if (!sample) {
        this.hint.set('چهره پیدا نشد؛ نور کافی و فاصلهٔ مناسب را بررسی کنید.');
      } else {
        this.hint.set('');
        this.advance(sample);
      }
    } catch {
      this.hint.set('پردازش تصویر با خطا مواجه شد؛ دوباره تلاش کنید.');
    } finally {
      this.busy = false;
      this.checkTimeout();
      this.loop();
    }
  }

  private advance(sample: FaceSample): void {
    switch (this.step()) {
      case 'neutral':
        if (this.stable < 2) {
          this.stable += 1;
          return;
        }

        this.baseline = sample;
        this.step.set('side1');
        this.resetStep();
        break;

      case 'side1': {
        const delta = sample.yaw - (this.baseline?.yaw ?? 0);
        if (Math.abs(delta) > 0.13) {
          this.side1Delta = delta;
          this.step.set('side2');
          this.resetStep();
        }
        break;
      }

      case 'side2': {
        const delta = sample.yaw - (this.baseline?.yaw ?? 0);
        if (Math.sign(delta) !== Math.sign(this.side1Delta) && Math.abs(delta) > 0.13) {
          this.step.set('blink');
          this.resetStep();
        }
        break;
      }

      case 'blink': {
        const closed = sample.ear < (this.baseline?.ear ?? 0.3) * 0.62;
        if (closed) {
          this.blinkSeen = true;
        } else if (this.blinkSeen) {
          this.step.set('final');
          this.resetStep();
        }
        break;
      }

      case 'final': {
        const yawOk = Math.abs(sample.yaw - (this.baseline?.yaw ?? 0)) < 0.09;
        const pitchOk = Math.abs(sample.pitch - (this.baseline?.pitch ?? 0)) < 0.09;
        if (yawOk && pitchOk) {
          this.frontalFrames += 1;
        } else {
          this.frontalFrames = 0;
        }

        if (this.frontalFrames >= 4 || Date.now() - this.finalSince > 4000) {
          void this.capture(sample);
        }
        break;
      }

      default:
        break;
    }
  }

  private async capture(sample: FaceSample): Promise<void> {
    const video = this.video?.nativeElement;
    if (!video || this.capturing) {
      return;
    }

    this.capturing = true;

    let descriptor = sample.descriptor;
    if (!descriptor || descriptor.length === 0) {
      const detailed = await this.face.detectFace(video, 416, true);
      if (detailed && detailed.descriptor.length > 0) {
        descriptor = detailed.descriptor;
      }
    }

    if (!descriptor || descriptor.length === 0) {
      this.capturing = false;
      this.error.set('تشخیص چهره ممکن نشد؛ دوباره تلاش کنید.');
      return;
    }

    const vw = video.videoWidth || 640;
    const vh = video.videoHeight || 480;
    const box = sample.box;
    const centerX = box.x + box.width / 2;
    const centerY = box.y + box.height / 2;
    const side = Math.min(vw, vh, Math.max(box.width, box.height) * 2.1);

    let sx = centerX - side / 2;
    let sy = centerY - side / 2;
    sx = Math.max(0, Math.min(vw - side, sx));
    sy = Math.max(0, Math.min(vh - side, sy));

    const canvas = document.createElement('canvas');
    canvas.width = 480;
    canvas.height = 480;
    const context = canvas.getContext('2d');
    if (!context) {
      this.capturing = false;
      return;
    }

    context.drawImage(video, sx, sy, side, side, 0, 0, 480, 480);

    canvas.toBlob(
      (blob) => {
        this.capturing = false;
        if (!blob) {
          this.error.set('ثبت تصویر انجام نشد؛ دوباره تلاش کنید.');
          return;
        }

        this.running = false;
        this.step.set('done');
        this.captured.emit({
          selfie: blob,
          descriptor,
          liveness: {
            side1: Number(this.side1Delta.toFixed(3)),
            side2: Number((sample.yaw - (this.baseline?.yaw ?? 0)).toFixed(3)),
            blink: this.blinkSeen,
            skipped: this.timeouts >= 2,
          },
        });
        this.stop();
      },
      'image/jpeg',
      0.86,
    );
  }

  private checkTimeout(): void {
    if (this.timedOut() || this.step() === 'done' || this.step() === 'idle') {
      return;
    }

    if (Date.now() > this.deadline) {
      this.timeouts += 1;
      this.timedOut.set(true);
    }
  }

  private draw(sample: FaceSample | null): void {
    const video = this.video?.nativeElement;
    const canvas = this.overlay?.nativeElement;
    if (!video || !canvas) {
      return;
    }

    const width = video.clientWidth;
    const height = video.clientHeight;
    if (width === 0 || height === 0) {
      return;
    }

    const dpr = window.devicePixelRatio || 1;
    if (canvas.width !== Math.round(width * dpr) || canvas.height !== Math.round(height * dpr)) {
      canvas.width = Math.round(width * dpr);
      canvas.height = Math.round(height * dpr);
    }

    const context = canvas.getContext('2d');
    if (!context) {
      return;
    }

    context.setTransform(dpr, 0, 0, dpr, 0, 0);
    context.clearRect(0, 0, width, height);

    if (!sample) {
      return;
    }

    const vw = video.videoWidth || 1;
    const vh = video.videoHeight || 1;
    const scale = Math.max(width / vw, height / vh);
    const offsetX = (width - vw * scale) / 2;
    const offsetY = (height - vh * scale) / 2;
    const x = offsetX + sample.box.x * scale;
    const y = offsetY + sample.box.y * scale;
    const w = sample.box.width * scale;
    const h = sample.box.height * scale;

    context.strokeStyle = this.step() === 'final' || this.step() === 'done' ? '#37c07a' : '#e0b45c';
    context.lineWidth = 3;
    context.beginPath();
    context.roundRect(x, y, w, h, 18);
    context.stroke();

    context.fillStyle = 'rgba(224, 180, 92, 0.12)';
    context.fill();
  }

  private stop(): void {
    this.running = false;
    if (this.timer) {
      clearTimeout(this.timer);
      this.timer = undefined;
    }

    this.stream?.getTracks().forEach((track) => track.stop());
    this.stream = undefined;

    const video = this.video?.nativeElement;
    if (video) {
      video.srcObject = null;
    }

    this.live.set(false);
  }
}
