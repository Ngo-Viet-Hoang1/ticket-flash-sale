import { getSectionPlacement, type StadiumZone } from "../../config/stadiumLayout";

export const PITCH_LENGTH = 105;
export const PITCH_WIDTH = 68;
export const APRON_LENGTH = 132;
export const APRON_WIDTH = 92;

export const STADIUM_DIMS = {
  standAT1Z: 44.0,
  standAT2Z: 57.5,
  standCT1X: 64.0,
  standCT2X: 77.0,
  cornerFrontX: 59.5,
  cornerFrontZ: 40.5,
  abHalfSpan: 49.5,
  cdHalfSpan: 30.5,
  ledZ: 38.5,
  ledX: 58.5,
  ledNSLength: 117,
  ledEWLength: 77,
  concourseBackZ: 60.6,
  concourseSlabZ: 58.8,
  concourseGlassZ: 57.6,
  concourseFasciaZ: 57.2,
  concourseLedZ: 56.8,
  concourseBackX: 79.8,
  concourseSlabX: 78.2,
  concourseFasciaX: 76.7,
  concourseLedX: 76.3,
  outerWallZ: 72.0,
  outerWallX: 91.0,
  abWingZ: 64.5,
  cdWingX: 83.7,
  yRoofOuter: 34.0,
  yRoofMid: 37.3,
  yRoofInner: 38.5,
  roofOuterZ: 72.5,
  roofMidZ: 50.5,
  roofInnerZ: 42.5,
  roofOuterX: 91.5,
  roofMidX: 70.0,
  roofInnerX: 62.0,
  cornerColX: 70.25,
  cornerColZ: 51.25,
  cornerInnerTrussX: 55.75,
  cornerInnerTrussZ: 36.5,
  scoreboardX: 61.0,
} as const;

export interface StandBlockSpec {
  name: string;
  frontX: number;
  frontZ: number;
  outX: number;
  outZ: number;
  tanX: number;
  tanZ: number;
  width: number;
  depth: number;
  yFront: number;
  yBack: number;
  tier: 1 | 2;
  isVip: boolean;
  isCorner: boolean;
  rows: number;
  cols: number;
}

export interface SeatCameraPose {
  position: [number, number, number];
  defaultYaw: number;
  defaultPitch: number;
  defaultFov: number;
  tier: 1 | 2;
  isVip: boolean;
}

function createBlock(
  name: string,
  frontX: number,
  frontZ: number,
  rawOutX: number,
  rawOutZ: number,
  width: number,
  depth: number,
  yFront: number,
  yBack: number,
  tier: 1 | 2,
  cols: number,
  isVip = false,
  isCorner = false
): StandBlockSpec {
  const len = Math.hypot(rawOutX, rawOutZ) || 1;
  const outX = rawOutX / len;
  const outZ = rawOutZ / len;
  // Facing pitch (-outX, -outZ) with Y-up: right-hand tangent is (outZ, -outX)
  return { name, frontX, frontZ, outX, outZ, tanX: outZ, tanZ: -outX, width, depth, yFront, yBack, tier, isVip, isCorner, rows: 10, cols };
}

function buildStandTier(
  stand: string,
  tier: 1 | 2,
  axis: "x" | "z",
  sign: -1 | 1,
  fixedCoord: number,
  count: number,
  startOffset: number,
  stepSpacing: number,
  width: number,
  depth: number,
  yFront: number,
  yBack: number,
  cols: number,
  vipIndices?: readonly number[]
): StandBlockSpec[] {
  return Array.from({ length: count }, (_, i) => {
    const num = tier * 100 + i + 1;
    const isVip = vipIndices?.includes(i) ?? false;
    const span = startOffset + i * stepSpacing;
    return createBlock(
      isVip ? `VIP-${stand}${num}` : `Stand ${stand} - Block ${stand}${num}`,
      axis === "z" ? span : fixedCoord,
      axis === "z" ? fixedCoord : span,
      axis === "x" ? sign : 0,
      axis === "z" ? sign : 0,
      width,
      depth,
      yFront,
      yBack,
      tier,
      isVip ? 16 : cols,
      isVip
    );
  });
}

const CORNER_SPECS: ReadonlyArray<[string, -1 | 1, -1 | 1]> = [
  ["Corner A-C (North-West)", -1, -1],
  ["Corner A-D (North-East)", 1, -1],
  ["Corner B-C (South-West)", -1, 1],
  ["Corner B-D (South-East)", 1, 1],
];

const ALL_BLOCK_SPECS: StandBlockSpec[] = [
  ...buildStandTier("A", 1, "z", -1, -STADIUM_DIMS.standAT1Z, 6, -40.5, 16.2, 14.6, 13.0, 2.0, 8.8, 18, [2, 3]),
  ...buildStandTier("A", 2, "z", -1, -STADIUM_DIMS.standAT2Z, 6, -40.5, 16.2, 14.6, 14.0, 13.4, 23.4, 18),
  ...buildStandTier("B", 1, "z", 1, STADIUM_DIMS.standAT1Z, 6, -40.5, 16.2, 14.6, 13.0, 2.0, 8.8, 18),
  ...buildStandTier("B", 2, "z", 1, STADIUM_DIMS.standAT2Z, 6, -40.5, 16.2, 14.6, 14.0, 13.4, 23.4, 18),
  ...buildStandTier("C", 1, "x", -1, -STADIUM_DIMS.standCT1X, 3, -19.6, 19.6, 17.8, 12.5, 2.0, 8.8, 20),
  ...buildStandTier("C", 2, "x", -1, -STADIUM_DIMS.standCT2X, 3, -19.6, 19.6, 17.8, 13.5, 13.4, 23.4, 20),
  ...buildStandTier("D", 1, "x", 1, STADIUM_DIMS.standCT1X, 3, -19.6, 19.6, 17.8, 12.5, 2.0, 8.8, 20),
  ...buildStandTier("D", 2, "x", 1, STADIUM_DIMS.standCT2X, 3, -19.6, 19.6, 17.8, 13.5, 13.4, 23.4, 20),
  ...CORNER_SPECS.map(([name, sx, sz]) =>
    createBlock(name, sx * STADIUM_DIMS.cornerFrontX, sz * STADIUM_DIMS.cornerFrontZ, sx, sz, 14.2, 13.5, 2.0, 11.4, 1, 16, false, true)
  ),
];

export const STADIUM_BLOCKS: Record<string, StandBlockSpec> = Object.fromEntries(
  ALL_BLOCK_SPECS.map((spec) => [spec.name, spec])
);

const ZONE_FALLBACK_BLOCK: Record<StadiumZone, string> = {
  NW: "Corner A-C (North-West)",
  N: "VIP-A103",
  NE: "Corner A-D (North-East)",
  W: "Stand C - Block C102",
  E: "Stand D - Block D102",
  SW: "Corner B-C (South-West)",
  S: "Stand B - Block B103",
  SE: "Corner B-D (South-East)",
};

const SIDE_MARGIN = 0.8;
const EYE_HEIGHT_METERS = 1.32;
const LOOK_TARGET: readonly [number, number, number] = [0, 0.5, 0];
const DEFAULT_CAMERA_FOV = 56;

const clamp = (value: number, min: number, max: number): number => Math.min(Math.max(value, min), max);

export function resolveExactStepSeatPosition(
  block: StandBlockSpec,
  rowIdx: number,
  colIdx: number
): { x: number; treadY: number; z: number } {
  const stepIdx = clamp(rowIdx, 0, block.rows - 1);
  const seatRatio = block.cols <= 1 ? 0.5 : colIdx / (block.cols - 1);
  const depthOffset = (stepIdx + 0.56) * (block.depth / block.rows);
  const treadY = block.yFront + ((stepIdx + 1) / block.rows) * (block.yBack - block.yFront);
  const lateralOffset = (clamp(seatRatio, 0, 1) - 0.5) * Math.max(block.width - SIDE_MARGIN * 2, 0.5);

  return {
    x: block.frontX + block.outX * depthOffset + block.tanX * lateralOffset,
    treadY,
    z: block.frontZ + block.outZ * depthOffset + block.tanZ * lateralOffset,
  };
}

export function computeSeatCameraPose(sectionName: string): SeatCameraPose {
  const block =
    STADIUM_BLOCKS[sectionName] ??
    STADIUM_BLOCKS[ZONE_FALLBACK_BLOCK[getSectionPlacement(sectionName).zone]];

  const rowRatio = 0.45;
  const stepDepth = block.depth / block.rows;
  const depthOffset = (0.56 + rowRatio * (block.rows - 1)) * stepDepth;
  const stepIdx = Math.min(Math.floor(rowRatio * block.rows), block.rows - 1);
  const stepTopY = block.yFront + ((stepIdx + 1) / block.rows) * (block.yBack - block.yFront);
  const slopedY =
    block.yFront +
    (depthOffset / block.depth) * (block.yBack - block.yFront) +
    ((block.yBack - block.yFront) / block.rows) * 0.5;
  const baseY = Math.max(stepTopY, slopedY);
  const py = baseY + EYE_HEIGHT_METERS;

  const px = block.frontX + block.outX * depthOffset;
  const pz = block.frontZ + block.outZ * depthOffset;

  const straightLen = Math.hypot(px, pz);
  const dx = 0.75 * LOOK_TARGET[0] + 0.25 * (px - block.outX * straightLen) - px;
  const dy = LOOK_TARGET[1] - py;
  const dz = 0.75 * LOOK_TARGET[2] + 0.25 * (pz - block.outZ * straightLen) - pz;

  return {
    position: [px, py, pz],
    defaultYaw: Math.atan2(-dx, -dz),
    defaultPitch: Math.atan2(dy, Math.hypot(dx, dz)),
    defaultFov: DEFAULT_CAMERA_FOV,
    tier: block.tier,
    isVip: block.isVip,
  };
}
