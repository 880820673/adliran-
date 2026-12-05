/** ابزارهای مشترک تصویر برای آپلود و برش چهره در مرورگر. */

export interface FaceBox {
  x: number;
  y: number;
  width: number;
  height: number;
}

export function loadImage(file: File): Promise<ImageBitmap | HTMLImageElement> {
  if (typeof createImageBitmap === 'function') {
    return createImageBitmap(file, { imageOrientation: 'from-image' }).catch(() => loadElement(file));
  }

  return loadElement(file);
}

export function fitCanvas(source: ImageBitmap | HTMLImageElement, max: number): HTMLCanvasElement {
  const width = source instanceof HTMLImageElement ? source.naturalWidth : source.width;
  const height = source instanceof HTMLImageElement ? source.naturalHeight : source.height;
  const scale = Math.min(1, max / Math.max(width, height));
  const canvas = document.createElement('canvas');
  canvas.width = Math.max(1, Math.round(width * scale));
  canvas.height = Math.max(1, Math.round(height * scale));

  const context = canvas.getContext('2d');
  if (context) {
    context.drawImage(source, 0, 0, canvas.width, canvas.height);
  }

  return canvas;
}

export function canvasToBlob(canvas: HTMLCanvasElement, quality: number): Promise<Blob> {
  return new Promise((resolve, reject) => {
    canvas.toBlob(
      (blob) => (blob ? resolve(blob) : reject(new Error('canvas-encode-failed'))),
      'image/jpeg',
      quality,
    );
  });
}

/** برش مربعی چهره با حاشیه، برای ذخیره و نمایش در پنل بررسی. */
export function cropFace(source: HTMLCanvasElement, box: FaceBox): Promise<Blob> {
  const side = Math.min(source.width, source.height, Math.max(box.width, box.height) * 2.1);
  let sx = box.x + box.width / 2 - side / 2;
  let sy = box.y + box.height / 2 - side / 2;
  sx = Math.max(0, Math.min(source.width - side, sx));
  sy = Math.max(0, Math.min(source.height - side, sy));

  const canvas = document.createElement('canvas');
  canvas.width = 480;
  canvas.height = 480;
  const context = canvas.getContext('2d');
  if (!context) {
    return Promise.reject(new Error('canvas-unavailable'));
  }

  context.drawImage(source, sx, sy, side, side, 0, 0, 480, 480);
  return canvasToBlob(canvas, 0.86);
}

function loadElement(file: File): Promise<HTMLImageElement> {
  return new Promise((resolve, reject) => {
    const url = URL.createObjectURL(file);
    const image = new Image();
    image.onload = () => {
      URL.revokeObjectURL(url);
      resolve(image);
    };
    image.onerror = () => {
      URL.revokeObjectURL(url);
      reject(new Error('image-load-failed'));
    };
    image.src = url;
  });
}
