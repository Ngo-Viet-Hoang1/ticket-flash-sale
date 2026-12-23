import * as THREE from "three";
import type { StandBlockSpec } from "./stadiumCamera";

type Vertex5 = [number, number, number, number, number];

export function createSteppedBowlGeometry(block: StandBlockSpec): THREE.BufferGeometry {
  const halfW = block.width / 2;
  const steps = block.rows;
  const stepDepth = block.depth / steps;
  const baseY = Math.max(0, block.yFront - 0.8);
  const uvScale = 0.22;

  const positions: number[] = [];
  const normals: number[] = [];
  const uvs: number[] = [];

  const pushQuad = (a: Vertex5, b: Vertex5, c: Vertex5, d: Vertex5) => {
    const ux = d[0] - a[0];
    const uy = d[1] - a[1];
    const uz = d[2] - a[2];
    const vx = c[0] - a[0];
    const vy = c[1] - a[1];
    const vz = c[2] - a[2];
    const nx = uy * vz - uz * vy;
    const ny = uz * vx - ux * vz;
    const nz = ux * vy - uy * vx;
    const invLen = 1 / (Math.hypot(nx, ny, nz) || 1);
    const fnx = nx * invLen;
    const fny = ny * invLen;
    const fnz = nz * invLen;

    for (const tri of [[a, d, c], [a, c, b]] as const) {
      for (const v of tri) {
        positions.push(v[0], v[1], v[2]);
        uvs.push(v[3], v[4]);
        normals.push(fnx, fny, fnz);
      }
    }
  };

  const pt = (lat: number, dep: number, y: number, u: number, v: number): Vertex5 => [
    block.frontX + block.outX * dep + block.tanX * lat,
    y,
    block.frontZ + block.outZ * dep + block.tanZ * lat,
    u * uvScale,
    v * uvScale,
  ];

  for (let s = 0; s < steps; s++) {
    const d0 = s * stepDepth;
    const d1 = (s + 1) * stepDepth;
    const yPrev = s === 0 ? baseY : block.yFront + (d0 / block.depth) * (block.yBack - block.yFront);
    const yTop = block.yFront + (d1 / block.depth) * (block.yBack - block.yFront);

    pushQuad(pt(-halfW, d0, yPrev, -halfW, yPrev), pt(halfW, d0, yPrev, halfW, yPrev), pt(halfW, d0, yTop, halfW, yTop), pt(-halfW, d0, yTop, -halfW, yTop));
    pushQuad(pt(-halfW, d0, yTop, -halfW, d0), pt(halfW, d0, yTop, halfW, d0), pt(halfW, d1, yTop, halfW, d1), pt(-halfW, d1, yTop, -halfW, d1));
    pushQuad(pt(-halfW, d1, baseY, d1, baseY), pt(-halfW, d0, baseY, d0, baseY), pt(-halfW, d0, yTop, d0, yTop), pt(-halfW, d1, yTop, d1, yTop));
    pushQuad(pt(halfW, d0, baseY, d0, baseY), pt(halfW, d1, baseY, d1, baseY), pt(halfW, d1, yTop, d1, yTop), pt(halfW, d0, yTop, d0, yTop));
  }

  pushQuad(pt(halfW, block.depth, baseY, halfW, baseY), pt(-halfW, block.depth, baseY, -halfW, baseY), pt(-halfW, block.depth, block.yBack, -halfW, block.yBack), pt(halfW, block.depth, block.yBack, halfW, block.yBack));
  pushQuad(pt(-halfW, 0, baseY, -halfW, 0), pt(-halfW, block.depth, baseY, -halfW, block.depth), pt(halfW, block.depth, baseY, halfW, block.depth), pt(halfW, 0, baseY, halfW, 0));

  const geo = new THREE.BufferGeometry();
  geo.setAttribute("position", new THREE.Float32BufferAttribute(positions, 3));
  geo.setAttribute("normal", new THREE.Float32BufferAttribute(normals, 3));
  geo.setAttribute("uv", new THREE.Float32BufferAttribute(uvs, 2));
  return geo;
}

export function createMergedSeatGeometry(): THREE.BufferGeometry {
  // Elevated modern bucket stadium seat (twin legs + pan + reclined backrest)
  const parts: Array<{ w: number; h: number; d: number; x: number; y: number; z: number; rx?: number }> = [
    { w: 0.06, h: 0.38, d: 0.09, x: -0.14, y: 0.19, z: 0.06 },
    { w: 0.06, h: 0.38, d: 0.09, x: 0.14, y: 0.19, z: 0.06 },
    { w: 0.44, h: 0.08, d: 0.40, x: 0, y: 0.40, z: -0.02, rx: -0.05 },
    { w: 0.44, h: 0.48, d: 0.075, x: 0, y: 0.66, z: 0.18, rx: 0.14 },
  ];

  const posList: number[] = [];
  const normList: number[] = [];
  const indexList: number[] = [];
  const matrix = new THREE.Matrix4();
  const quat = new THREE.Quaternion();
  const euler = new THREE.Euler();
  const scale = new THREE.Vector3(1, 1, 1);
  const posVec = new THREE.Vector3();
  let vertexOffset = 0;

  for (const part of parts) {
    const box = new THREE.BoxGeometry(part.w, part.h, part.d);
    quat.setFromEuler(euler.set(part.rx ?? 0, 0, 0, "YXZ"));
    box.applyMatrix4(matrix.compose(posVec.set(part.x, part.y, part.z), quat, scale));

    const posAttr = box.getAttribute("position");
    const normAttr = box.getAttribute("normal");
    const indexAttr = box.getIndex();

    if (vertexOffset + posAttr.count > 65535) {
      box.dispose();
      throw new Error("Seat geometry exceeds Uint16Array index range.");
    }

    for (let i = 0; i < posAttr.count; i++) {
      posList.push(posAttr.getX(i), posAttr.getY(i), posAttr.getZ(i));
      normList.push(normAttr.getX(i), normAttr.getY(i), normAttr.getZ(i));
    }
    if (indexAttr) {
      for (let i = 0; i < indexAttr.count; i++) indexList.push(indexAttr.getX(i) + vertexOffset);
    }

    vertexOffset += posAttr.count;
    box.dispose();
  }

  const merged = new THREE.BufferGeometry();
  merged.setAttribute("position", new THREE.Float32BufferAttribute(posList, 3));
  merged.setAttribute("normal", new THREE.Float32BufferAttribute(normList, 3));
  merged.setIndex(new THREE.BufferAttribute(new Uint16Array(indexList), 1));
  return merged;
}

export function mergeBufferGeometries(geos: THREE.BufferGeometry[]): THREE.BufferGeometry {
  const totalVerts = geos.reduce((sum, g) => sum + g.getAttribute("position").count, 0);
  const positions = new Float32Array(totalVerts * 3);
  const normals = new Float32Array(totalVerts * 3);
  const uvs = new Float32Array(totalVerts * 2);

  let offset = 0;
  for (const g of geos) {
    const pos = g.getAttribute("position") as THREE.BufferAttribute;
    const norm = g.getAttribute("normal") as THREE.BufferAttribute;
    const uv = g.getAttribute("uv") as THREE.BufferAttribute;
    positions.set(pos.array as Float32Array, offset * 3);
    normals.set(norm.array as Float32Array, offset * 3);
    uvs.set(uv.array as Float32Array, offset * 2);
    offset += pos.count;
    g.dispose();
  }

  const merged = new THREE.BufferGeometry();
  merged.setAttribute("position", new THREE.BufferAttribute(positions, 3));
  merged.setAttribute("normal", new THREE.BufferAttribute(normals, 3));
  merged.setAttribute("uv", new THREE.BufferAttribute(uvs, 2));
  return merged;
}

export function createSlopedQuadGeometry(
  p0: [number, number, number],
  p1: [number, number, number],
  p2: [number, number, number],
  p3: [number, number, number],
  uvScaleU: number,
  uvScaleV: number
): THREE.BufferGeometry {
  const lenU =
    (Math.hypot(p1[0] - p0[0], p1[1] - p0[1], p1[2] - p0[2]) +
      Math.hypot(p2[0] - p3[0], p2[1] - p3[1], p2[2] - p3[2])) *
    0.5;
  const lenV =
    (Math.hypot(p3[0] - p0[0], p3[1] - p0[1], p3[2] - p0[2]) +
      Math.hypot(p2[0] - p1[0], p2[1] - p1[1], p2[2] - p1[2])) *
    0.5;
  const uMax = lenU * uvScaleU;
  const vMax = lenV * uvScaleV;

  const geo = new THREE.BufferGeometry();
  geo.setAttribute(
    "position",
    new THREE.BufferAttribute(
      new Float32Array([p0[0], p0[1], p0[2], p1[0], p1[1], p1[2], p2[0], p2[1], p2[2], p0[0], p0[1], p0[2], p2[0], p2[1], p2[2], p3[0], p3[1], p3[2]]),
      3
    )
  );
  geo.setAttribute("uv", new THREE.BufferAttribute(new Float32Array([0, 0, uMax, 0, uMax, vMax, 0, 0, uMax, vMax, 0, vMax]), 2));
  geo.computeVertexNormals();
  return geo;
}
