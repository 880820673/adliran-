import { Injectable } from '@angular/core';

export interface FaceSample {
  descriptor: Float32Array;
  box: { x: number; y: number; width: number; height: number };
  /** چرخش افقی سر نسبت به مرکز چشم‌ها (تقریبی). */
  yaw: number;
  /** زاویهٔ عمودی سر (تقریبی). */
  pitch: number;
  /** نسبت باز بودن چشم‌ها؛ مقدار کمتر از ۰٫۲ یعنی چشم بسته. */
  ear: number;
}

export interface CardFace {
  descriptor: Float32Array;
  box: { x: number; y: number; width: number; height: number };
}

const SCRIPT_PATH = 'vendor/face-api/face-api.js';
const MODELS_PATH = 'vendor/face-api/models';

/**
 * بارگذاری تنبل (lazy) کتابخانهٔ face-api و مدل‌های تشخیص/تطبیق چهره.
 * همهٔ پردازش‌ها در مرورگر کاربر انجام می‌شود و تصاویر برای تطبیق به سرور نمی‌روند.
 */
@Injectable({ providedIn: 'root' })
export class FaceService {
  private scriptPromise?: Promise<any>;
  private modelPromise?: Promise<any>;

  private get api(): any {
    return (window as any).faceapi;
  }

  async load(): Promise<any> {
    const api = await this.loadScript();
    if (!this.modelPromise) {
      const base = this.absolute(MODELS_PATH);
      this.modelPromise = Promise.all([
        api.nets.tinyFaceDetector.loadFromUri(base),
        api.nets.faceLandmark68Net.loadFromUri(base),
        api.nets.faceRecognitionNet.loadFromUri(base),
      ]).then(() => api);
    }

    return this.modelPromise;
  }

  async detectCard(image: HTMLImageElement | HTMLCanvasElement): Promise<CardFace | null> {
    const api = await this.load();
    const options = new api.TinyFaceDetectorOptions({ inputSize: 416, scoreThreshold: 0.4 });
    const result = await api
      .detectSingleFace(image, options)
      .withFaceLandmarks()
      .withFaceDescriptor();

    if (!result) {
      return null;
    }

    const box = result.detection.box;
    return {
      descriptor: result.descriptor,
      box: { x: box.x, y: box.y, width: box.width, height: box.height },
    };
  }

  async detectFace(
    source: HTMLVideoElement | HTMLCanvasElement,
    inputSize = 320,
    withDescriptor = false,
  ): Promise<FaceSample | null> {
    const api = await this.load();
    const options = new api.TinyFaceDetectorOptions({ inputSize, scoreThreshold: 0.5 });
    let task = api.detectSingleFace(source, options).withFaceLandmarks();
    if (withDescriptor) {
      task = task.withFaceDescriptor();
    }

    const result = await task;
    if (!result) {
      return null;
    }

    const landmarks = result.landmarks;
    const nose = landmarks.getNose();
    const leftEye = landmarks.getLeftEye();
    const rightEye = landmarks.getRightEye();
    const box = result.detection.box;

    const eyeMidX = (leftEye[0].x + rightEye[3].x) / 2;
    const eyeMidY = (leftEye[0].y + rightEye[3].y) / 2;
    const eyeDistance = Math.abs(leftEye[0].x - rightEye[3].x) || 1;
    const noseTip = nose[3] ?? nose[0];

    return {
      descriptor: result.descriptor ?? new Float32Array(0),
      box: { x: box.x, y: box.y, width: box.width, height: box.height },
      yaw: (noseTip.x - eyeMidX) / eyeDistance,
      pitch: (noseTip.y - eyeMidY) / (box.height || 1),
      ear: (eyeAspect(leftEye) + eyeAspect(rightEye)) / 2,
    };
  }

  /** فاصلهٔ اقلیدسی دو توصیفگر چهره؛ کمتر از ۰٫۶ معمولاً یعنی یک شخص. */
  distance(a: Float32Array, b: Float32Array): number {
    let sum = 0;
    for (let i = 0; i < a.length; i += 1) {
      const diff = a[i] - b[i];
      sum += diff * diff;
    }

    return Math.sqrt(sum);
  }

  private loadScript(): Promise<any> {
    if (this.api) {
      return Promise.resolve(this.api);
    }

    if (!this.scriptPromise) {
      this.scriptPromise = new Promise((resolve, reject) => {
        const script = document.createElement('script');
        script.src = this.absolute(SCRIPT_PATH);
        script.async = true;
        script.onload = () => resolve((window as any).faceapi);
        script.onerror = () => reject(new Error('face-api-load-failed'));
        document.head.appendChild(script);
      });
    }

    return this.scriptPromise;
  }

  private absolute(path: string): string {
    return new URL(path, document.baseURI).href;
  }
}

function eyeAspect(points: { x: number; y: number }[]): number {
  if (points.length < 6) {
    return 0.3;
  }

  const vertical = distance(points[1], points[5]) + distance(points[2], points[4]);
  const horizontal = distance(points[0], points[3]) * 2;
  return horizontal === 0 ? 0.3 : vertical / horizontal;
}

function distance(a: { x: number; y: number }, b: { x: number; y: number }): number {
  return Math.hypot(a.x - b.x, a.y - b.y);
}
