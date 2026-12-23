import * as THREE from "three";
import { PITCH_LENGTH, PITCH_WIDTH } from "./stadiumCamera";

function createCanvas(width: number, height: number): { canvas: HTMLCanvasElement; ctx: CanvasRenderingContext2D } {
  const canvas = document.createElement("canvas");
  canvas.width = width;
  canvas.height = height;
  const ctx = canvas.getContext("2d");
  if (!ctx) throw new Error("Unable to acquire 2D canvas context for procedural stadium texture.");
  return { canvas, ctx };
}

function finalizeTexture(
  canvas: HTMLCanvasElement,
  options?: { repeat?: [number, number]; wrap?: boolean; anisotropy?: number }
): THREE.CanvasTexture {
  const texture = new THREE.CanvasTexture(canvas);
  texture.colorSpace = THREE.SRGBColorSpace;
  if (options?.wrap) {
    texture.wrapS = THREE.RepeatWrapping;
    texture.wrapT = THREE.RepeatWrapping;
  } else if (options?.repeat) {
    texture.wrapS = THREE.RepeatWrapping;
  }
  if (options?.repeat) texture.repeat.set(options.repeat[0], options.repeat[1]);
  if (options?.anisotropy !== undefined) texture.anisotropy = options.anisotropy;
  texture.needsUpdate = true;
  return texture;
}

export function createPitchTexture(): THREE.CanvasTexture {
  const width = 2048;
  const height = 1024;
  const { canvas, ctx } = createCanvas(width, height);

  const stripeCount = 18;
  const stripeW = width / stripeCount;
  for (let i = 0; i < stripeCount; i++) {
    ctx.fillStyle = i % 2 === 0 ? "#4d8546" : "#619c56";
    ctx.fillRect(i * stripeW, 0, Math.ceil(stripeW) + 1, height);
  }

  // Scale factors so world-space circular markings stay round on 105m x 68m plane
  const pxX = width / PITCH_LENGTH;
  const pxY = height / PITCH_WIDTH;
  const margin = 4;

  ctx.strokeStyle = "rgba(255, 255, 255, 0.92)";
  ctx.fillStyle = "rgba(255, 255, 255, 0.92)";
  ctx.lineWidth = 3.2;

  const strokeEllipse = (x: number, y: number, rx: number, ry: number, start = 0, end = Math.PI * 2) => {
    ctx.beginPath();
    ctx.ellipse(x, y, rx, ry, 0, start, end);
    ctx.stroke();
  };
  const fillDot = (x: number, y: number, rx: number, ry: number) => {
    ctx.beginPath();
    ctx.ellipse(x, y, rx, ry, 0, 0, Math.PI * 2);
    ctx.fill();
  };

  ctx.strokeRect(margin, margin, width - margin * 2, height - margin * 2);
  ctx.beginPath();
  ctx.moveTo(width / 2, margin);
  ctx.lineTo(width / 2, height - margin);
  ctx.stroke();
  strokeEllipse(width / 2, height / 2, 9.15 * pxX, 9.15 * pxY);
  fillDot(width / 2, height / 2, 0.35 * pxX, 0.35 * pxY);

  const arcHalfAngle = Math.acos((16.5 - 11) / 9.15);
  for (const isLeft of [true, false]) {
    const lineX = isLeft ? margin : width - margin;
    const penW = 16.5 * pxX;
    const penH = 40.32 * pxY;
    const goalW = 5.5 * pxX;
    const goalH = 18.32 * pxY;
    const spotX = lineX + (isLeft ? 1 : -1) * 11 * pxX;

    ctx.strokeRect(isLeft ? lineX : lineX - penW, (height - penH) / 2, penW, penH);
    ctx.strokeRect(isLeft ? lineX : lineX - goalW, (height - goalH) / 2, goalW, goalH);
    fillDot(spotX, height / 2, 0.32 * pxX, 0.32 * pxY);
    strokeEllipse(spotX, height / 2, 9.15 * pxX, 9.15 * pxY, isLeft ? -arcHalfAngle : Math.PI - arcHalfAngle, isLeft ? arcHalfAngle : Math.PI + arcHalfAngle);
    strokeEllipse(lineX, margin, pxX, pxY, isLeft ? 0 : Math.PI / 2, isLeft ? Math.PI / 2 : Math.PI);
    strokeEllipse(lineX, height - margin, pxX, pxY, isLeft ? -Math.PI / 2 : Math.PI, isLeft ? 0 : Math.PI * 1.5);
  }

  return finalizeTexture(canvas, { anisotropy: 4 });
}

export function createSkyDomeTexture(): THREE.CanvasTexture {
  const width = 512;
  const height = 256;
  const { canvas, ctx } = createCanvas(width, height);

  const skyGrad = ctx.createLinearGradient(0, 0, 0, height);
  skyGrad.addColorStop(0.0, "#5a95d1");
  skyGrad.addColorStop(0.35, "#8ec0eb");
  skyGrad.addColorStop(0.65, "#cde3f6");
  skyGrad.addColorStop(1.0, "#e8f2fb");
  ctx.fillStyle = skyGrad;
  ctx.fillRect(0, 0, width, height);

  const sunX = width * 0.68;
  const sunY = height * 0.27;
  const sunGrad = ctx.createRadialGradient(sunX, sunY, 4, sunX, sunY, 85);
  sunGrad.addColorStop(0, "rgba(255, 252, 232, 0.92)");
  sunGrad.addColorStop(0.22, "rgba(255, 245, 210, 0.45)");
  sunGrad.addColorStop(1, "rgba(255, 245, 210, 0)");
  ctx.fillStyle = sunGrad;
  ctx.fillRect(0, 0, width, height);

  const cloudPuffs: Array<[number, number, number, number, number]> = [
    [65, 113, 37.5, 12, 0.66], [92.5, 109, 30, 13, 0.74], [117.5, 114, 35, 11, 0.6],
    [215, 105, 44, 14, 0.64], [246, 101, 34, 14, 0.73], [277.5, 107, 36, 11, 0.6],
    [410, 115, 46, 12.5, 0.64], [442.5, 110, 34, 13.5, 0.72], [472.5, 116, 37, 11, 0.6],
  ];
  for (const [cx, cy, rx, ry, alpha] of cloudPuffs) {
    ctx.save();
    ctx.translate(cx, cy);
    ctx.scale(rx / ry, 1);
    const puff = ctx.createRadialGradient(0, 0, ry * 0.15, 0, 0, ry);
    puff.addColorStop(0, `rgba(255, 255, 255, ${alpha})`);
    puff.addColorStop(0.65, `rgba(250, 253, 255, ${alpha * 0.55})`);
    puff.addColorStop(1, "rgba(255, 255, 255, 0)");
    ctx.fillStyle = puff;
    ctx.beginPath();
    ctx.arc(0, 0, ry, 0, Math.PI * 2);
    ctx.fill();
    ctx.restore();
  }

  return finalizeTexture(canvas);
}

export function createScoreboardTexture(eventTitle: string): THREE.CanvasTexture {
  const width = 1024;
  const height = 320;
  const { canvas, ctx } = createCanvas(width, height);

  ctx.fillStyle = "#162238";
  ctx.fillRect(0, 0, width, height);

  ctx.fillStyle = "rgba(255, 255, 255, 0.035)";
  for (let x = 0; x < width; x += 8) ctx.fillRect(x, 0, 1, height);
  for (let y = 0; y < height; y += 8) ctx.fillRect(0, y, width, 1);

  const barGrad = ctx.createLinearGradient(0, 0, width, 0);
  barGrad.addColorStop(0, "#10b981");
  barGrad.addColorStop(0.5, "#f59e0b");
  barGrad.addColorStop(1, "#10b981");
  ctx.fillStyle = barGrad;
  ctx.fillRect(0, 0, width, 10);
  ctx.fillRect(0, height - 10, width, 10);

  ctx.textAlign = "center";
  ctx.fillStyle = "#10b981";
  ctx.font = "700 22px system-ui, -apple-system, sans-serif";
  ctx.fillText("MATCHDAY LIVE", width / 2, 54);

  const cleanTitle = (eventTitle.trim() || "STADIUM FLASH SALE").slice(0, 38).toUpperCase();
  ctx.fillStyle = "#e2e8f0";
  ctx.font = "700 26px system-ui, -apple-system, sans-serif";
  ctx.fillText(cleanTitle, width / 2, 98);

  ctx.fillStyle = "#f8fafc";
  ctx.font = "800 72px ui-monospace, SFMono-Regular, Menlo, monospace";
  ctx.fillText("HOME   0 - 0   AWAY", width / 2, 202);

  ctx.fillStyle = "#1e2f4d";
  ctx.fillRect(width / 2 - 90, 232, 180, 48);
  ctx.strokeStyle = "#f59e0b";
  ctx.lineWidth = 2;
  ctx.strokeRect(width / 2 - 90, 232, 180, 48);

  ctx.fillStyle = "#fbbf24";
  ctx.font = "700 28px ui-monospace, SFMono-Regular, Menlo, monospace";
  ctx.fillText("00:00", width / 2, 266);

  return finalizeTexture(canvas, { anisotropy: 4 });
}

export function createRibbonTexture(): THREE.CanvasTexture {
  const width = 1024;
  const height = 96;
  const { canvas, ctx } = createCanvas(width, height);

  ctx.fillStyle = "#162238";
  ctx.fillRect(0, 0, width, height);
  ctx.fillStyle = "#10b981";
  ctx.fillRect(0, 0, width, 6);
  ctx.fillStyle = "#f59e0b";
  ctx.fillRect(0, height - 6, width, 6);
  ctx.fillStyle = "#1e2f4d";
  ctx.fillRect(16, 14, width - 32, height - 28);

  ctx.fillStyle = "#e2e8f0";
  ctx.font = "800 32px system-ui, -apple-system, sans-serif";
  ctx.textAlign = "center";
  ctx.textBaseline = "middle";
  ctx.fillText("TICKETFLASHSALE   •   LIVE MATCHDAY   •   WELCOME", width / 2, height / 2);

  return finalizeTexture(canvas, { repeat: [6, 1], anisotropy: 4 });
}

export function createConcreteTexture(): THREE.CanvasTexture {
  const size = 512;
  const { canvas, ctx } = createCanvas(size, size);
  ctx.fillStyle = "#c6cfd9";
  ctx.fillRect(0, 0, size, size);

  for (const [offset, stroke, lw] of [[0, "rgba(71, 85, 105, 0.20)", 2], [2, "rgba(255, 255, 255, 0.26)", 1]] as const) {
    ctx.strokeStyle = stroke;
    ctx.lineWidth = lw;
    for (let p = offset; p < size; p += 128) {
      ctx.beginPath();
      ctx.moveTo(p, 0);
      ctx.lineTo(p, size);
      ctx.moveTo(0, p);
      ctx.lineTo(size, p);
      ctx.stroke();
    }
  }

  return finalizeTexture(canvas, { wrap: true, anisotropy: 4 });
}

export function createRoofUndersideTexture(): THREE.CanvasTexture {
  const size = 256;
  const { canvas, ctx } = createCanvas(size, size);
  ctx.fillStyle = "#64748b";
  ctx.fillRect(0, 0, size, size);

  const ribCount = 24;
  const ribW = size / ribCount;
  for (let i = 0; i < ribCount; i++) {
    const x = i * ribW;
    const grad = ctx.createLinearGradient(x, 0, x + ribW, 0);
    grad.addColorStop(0.0, "#5d6d82");
    grad.addColorStop(0.28, "#7a8ba0");
    grad.addColorStop(0.55, "#697a90");
    grad.addColorStop(0.82, "#5d6d82");
    grad.addColorStop(1.0, "#64748b");
    ctx.fillStyle = grad;
    ctx.fillRect(x, 0, Math.ceil(ribW) + 1, size);
    ctx.fillStyle = "rgba(241, 245, 249, 0.28)";
    ctx.fillRect(x + ribW * 0.26, 0, 1.5, size);
  }

  ctx.fillStyle = "rgba(30, 41, 59, 0.22)";
  for (let y = 0; y < size; y += 64) ctx.fillRect(0, y, size, 3);

  return finalizeTexture(canvas, { wrap: true, anisotropy: 4 });
}
