import * as THREE from "three";
import { APRON_LENGTH, APRON_WIDTH, PITCH_LENGTH, PITCH_WIDTH, STADIUM_DIMS } from "./stadiumCamera";
import { createSlopedQuadGeometry } from "./stadiumGeometry";
import { createPitchTexture, createRoofUndersideTexture, createScoreboardTexture } from "./stadiumTextures";

type Vec3Tuple = [number, number, number];

function addBox(
  parent: THREE.Object3D,
  size: Vec3Tuple,
  mat: THREE.Material,
  pos: Vec3Tuple,
  opts?: { rotY?: number; rotX?: number; castShadow?: boolean; receiveShadow?: boolean }
): THREE.Mesh {
  const mesh = new THREE.Mesh(new THREE.BoxGeometry(size[0], size[1], size[2]), mat);
  mesh.position.set(pos[0], pos[1], pos[2]);
  if (opts?.rotY !== undefined) mesh.rotation.y = opts.rotY;
  if (opts?.rotX !== undefined) mesh.rotation.x = opts.rotX;
  if (opts?.castShadow) mesh.castShadow = true;
  if (opts?.receiveShadow) mesh.receiveShadow = true;
  parent.add(mesh);
  return mesh;
}

function addMesh(
  parent: THREE.Object3D,
  geo: THREE.BufferGeometry,
  mat: THREE.Material,
  pos: Vec3Tuple,
  opts?: { rotX?: number; rotY?: number; rotZ?: number; castShadow?: boolean; receiveShadow?: boolean }
): THREE.Mesh {
  const mesh = new THREE.Mesh(geo, mat);
  mesh.position.set(pos[0], pos[1], pos[2]);
  if (opts?.rotX !== undefined) mesh.rotation.x = opts.rotX;
  if (opts?.rotY !== undefined) mesh.rotation.y = opts.rotY;
  if (opts?.rotZ !== undefined) mesh.rotation.z = opts.rotZ;
  if (opts?.castShadow) mesh.castShadow = true;
  if (opts?.receiveShadow) mesh.receiveShadow = true;
  parent.add(mesh);
  return mesh;
}

function placeInstance(
  inst: THREE.InstancedMesh,
  index: number,
  matrix: THREE.Matrix4,
  pos: THREE.Vector3,
  quat: THREE.Quaternion,
  scale: THREE.Vector3
): void {
  inst.setMatrixAt(index, matrix.compose(pos, quat, scale));
}

function addWallWithClerestory(
  scene: THREE.Scene,
  cx: number,
  cz: number,
  length: number,
  rotY: number,
  solidBottomY: number,
  solidTopY: number,
  clerestoryTopY: number,
  concreteMat: THREE.Material,
  clerestoryMat: THREE.Material
): void {
  const solidH = solidTopY - solidBottomY;
  const glassH = clerestoryTopY - solidTopY;
  addBox(scene, [length, solidH, 0.75], concreteMat, [cx, solidBottomY + solidH / 2, cz], { rotY, castShadow: true, receiveShadow: true });
  addBox(scene, [length, glassH, 0.16], clerestoryMat, [cx, solidTopY + glassH / 2, cz], { rotY });
}

function addRoofPanel(
  scene: THREE.Scene,
  p0: Vec3Tuple,
  p1: Vec3Tuple,
  p2: Vec3Tuple,
  p3: Vec3Tuple,
  material: THREE.Material,
  castShadow: boolean
): void {
  const mesh = new THREE.Mesh(createSlopedQuadGeometry(p0, p1, p2, p3, 0.08, 0.08), material);
  mesh.castShadow = castShadow;
  mesh.receiveShadow = true;
  scene.add(mesh);
}

function addGoals(scene: THREE.Scene): void {
  const postMat = new THREE.MeshStandardMaterial({ color: "#f8fafc", roughness: 0.3, metalness: 0.2 });
  const netMat = new THREE.MeshBasicMaterial({ color: "#f8fafc", transparent: true, opacity: 0.28, side: THREE.DoubleSide });

  const postR = 0.065;
  const goalW = 7.32;
  const goalH = 2.44;
  const goalD = 2.2;
  const postGeo = new THREE.CylinderGeometry(postR, postR, goalH, 10);
  const crossbarGeo = new THREE.CylinderGeometry(postR, postR, goalW + postR * 2, 10);
  const sideBarGeo = new THREE.CylinderGeometry(postR * 0.75, postR * 0.75, goalD, 8);
  const sideNetGeo = new THREE.PlaneGeometry(goalD, goalH);
  const rearNetGeo = new THREE.PlaneGeometry(goalW, goalH);
  const topNetGeo = new THREE.PlaneGeometry(goalD, goalW);

  for (const side of [-1, 1] as const) {
    const group = new THREE.Group();
    const xLine = side * (PITCH_LENGTH / 2);
    for (const zSign of [-1, 1] as const) {
      const zPost = zSign * (goalW / 2);
      addMesh(group, postGeo, postMat, [xLine, goalH / 2, zPost], { castShadow: true });
      addMesh(group, sideBarGeo, postMat, [xLine + side * (goalD / 2), goalH, zPost], { rotZ: Math.PI / 2 });
      addMesh(group, sideBarGeo, postMat, [xLine + side * (goalD / 2), 0.06, zPost], { rotZ: Math.PI / 2 });
      addMesh(group, postGeo, postMat, [xLine + side * goalD, goalH / 2, zPost]);
      addMesh(group, sideNetGeo, netMat, [xLine + side * (goalD / 2), goalH / 2, zPost]);
    }
    addMesh(group, crossbarGeo, postMat, [xLine, goalH, 0], { rotX: Math.PI / 2, castShadow: true });
    addMesh(group, crossbarGeo, postMat, [xLine + side * goalD, goalH, 0], { rotX: Math.PI / 2 });
    addMesh(group, rearNetGeo, netMat, [xLine + side * goalD, goalH / 2, 0], { rotY: Math.PI / 2 });
    addMesh(group, topNetGeo, netMat, [xLine + side * (goalD / 2), goalH, 0], { rotX: Math.PI / 2 });
    scene.add(group);
  }
}

function addDugouts(scene: THREE.Scene): void {
  const shelterMat = new THREE.MeshStandardMaterial({ color: "#93c5fd", transparent: true, opacity: 0.36, roughness: 0.14, metalness: 0.2 });
  const frameMat = new THREE.MeshStandardMaterial({ color: "#475569", roughness: 0.4, metalness: 0.55 });
  const benchMat = new THREE.MeshLambertMaterial({ color: "#1e293b" });

  for (const xPos of [-12, 12] as const) {
    const group = new THREE.Group();
    group.position.set(xPos, 0, -35.8);
    addBox(group, [6.8, 1.95, 0.12], shelterMat, [0, 1.0, -0.6]);
    addBox(group, [7.0, 0.12, 1.45], frameMat, [0, 2.02, 0.05], { rotX: 0.08 });
    addBox(group, [0.1, 1.95, 1.35], shelterMat, [-3.4, 1.0, 0]);
    addBox(group, [0.1, 1.95, 1.35], shelterMat, [3.4, 1.0, 0]);
    addBox(group, [6.2, 0.42, 0.55], benchMat, [0, 0.28, -0.15]);
    scene.add(group);
  }
}

export function addPitchAndAccessories(scene: THREE.Scene, ledBoardMat: THREE.Material): void {
  const groundLayers: Array<[number, number, THREE.Material, number]> = [
    [520, 520, new THREE.MeshLambertMaterial({ color: "#d4dce5" }), -0.2],
    [APRON_LENGTH, APRON_WIDTH, new THREE.MeshLambertMaterial({ color: "#42753d" }), 0.01],
    [PITCH_LENGTH, PITCH_WIDTH, new THREE.MeshLambertMaterial({ map: createPitchTexture() }), 0.04],
  ];
  for (const [w, h, mat, y] of groundLayers) {
    addMesh(scene, new THREE.PlaneGeometry(w, h), mat, [0, y, 0], { rotX: -Math.PI / 2, receiveShadow: true });
  }

  const nsBoardGeo = new THREE.BoxGeometry(STADIUM_DIMS.ledNSLength, 1.05, 0.35);
  const ewBoardGeo = new THREE.BoxGeometry(0.35, 1.05, STADIUM_DIMS.ledEWLength);
  for (const sign of [-1, 1] as const) {
    addMesh(scene, nsBoardGeo, ledBoardMat, [0, 0.525, sign * STADIUM_DIMS.ledZ]);
    addMesh(scene, ewBoardGeo, ledBoardMat, [sign * STADIUM_DIMS.ledX, 0.525, 0]);
  }

  addGoals(scene);
  addDugouts(scene);
}

export function addArchitecturalEnclosureShell(
  scene: THREE.Scene,
  concreteMat: THREE.Material,
  ledBoardMat: THREE.Material
): void {
  const concourseWallMat = new THREE.MeshLambertMaterial({ color: "#c4cdd7" });
  const hospitalityGlassMat = new THREE.MeshStandardMaterial({
    color: "#7dd3fc", emissive: new THREE.Color("#bae6fd"), emissiveIntensity: 0.15,
    roughness: 0.12, metalness: 0.15, transparent: true, opacity: 0.72,
  });
  const fasciaMat = new THREE.MeshLambertMaterial({ color: "#d6dee7" });
  const clerestoryMat = new THREE.MeshStandardMaterial({
    color: "#dbeafe", emissive: new THREE.Color("#e0f2fe"), emissiveIntensity: 0.14,
    transparent: true, opacity: 0.48, roughness: 0.16, metalness: 0.1, side: THREE.DoubleSide,
  });

  for (const s of [-1, 1] as const) {
    addBox(scene, [100, 4.6, 0.7], concourseWallMat, [0, 11.1, s * STADIUM_DIMS.concourseBackZ], { receiveShadow: true });
    addBox(scene, [100, 0.3, 4.4], concreteMat, [0, 8.75, s * STADIUM_DIMS.concourseSlabZ]);
    addBox(scene, [100, 0.35, 4.4], concreteMat, [0, 13.35, s * STADIUM_DIMS.concourseSlabZ]);
    addBox(scene, [97, 3.2, 0.16], hospitalityGlassMat, [0, 10.9, s * STADIUM_DIMS.concourseGlassZ]);
    addBox(scene, [99, 1.05, 0.7], fasciaMat, [0, 12.95, s * STADIUM_DIMS.concourseFasciaZ]);
    addBox(scene, [97.5, 0.42, 0.12], ledBoardMat, [0, 12.95, s * STADIUM_DIMS.concourseLedZ]);

    addBox(scene, [0.7, 4.6, 61], concourseWallMat, [s * STADIUM_DIMS.concourseBackX, 11.1, 0], { receiveShadow: true });
    addBox(scene, [4.0, 0.3, 61], concreteMat, [s * STADIUM_DIMS.concourseSlabX, 8.75, 0]);
    addBox(scene, [4.0, 0.35, 61], concreteMat, [s * STADIUM_DIMS.concourseSlabX, 13.35, 0]);
    addBox(scene, [0.7, 1.05, 60], fasciaMat, [s * STADIUM_DIMS.concourseFasciaX, 12.95, 0]);
    addBox(scene, [0.12, 0.42, 58.5], ledBoardMat, [s * STADIUM_DIMS.concourseLedX, 12.95, 0]);

    addWallWithClerestory(scene, 0, s * STADIUM_DIMS.outerWallZ, 99.6, 0, 22.8, 30.2, STADIUM_DIMS.yRoofOuter, concreteMat, clerestoryMat);
    addWallWithClerestory(scene, s * STADIUM_DIMS.outerWallX, 0, 61.6, Math.PI / 2, 22.8, 30.2, STADIUM_DIMS.yRoofOuter, concreteMat, clerestoryMat);
  }

  for (const [sx, sz] of [[-1, -1], [1, -1], [-1, 1], [1, 1]] as const) {
    const pAx = sx * STADIUM_DIMS.abHalfSpan;
    const pAz = sz * STADIUM_DIMS.outerWallZ;
    const pBx = sx * STADIUM_DIMS.outerWallX;
    const pBz = sz * STADIUM_DIMS.cdHalfSpan;
    const midX = (pAx + pBx) / 2;
    const midZ = (pAz + pBz) / 2;
    const wallLen = Math.hypot(pBx - pAx, pBz - pAz) + 0.8;
    const rotY = -Math.atan2(pBz - pAz, pBx - pAx);

    addWallWithClerestory(scene, midX, midZ, wallLen, rotY, 0, 30.2, STADIUM_DIMS.yRoofOuter, concreteMat, clerestoryMat);

    const inLen = Math.hypot(midX, midZ) || 1;
    addBox(scene, [wallLen - 1.0, 0.45, 5.2], concreteMat, [midX - (midX / inLen) * 2.2, 11.15, midZ - (midZ / inLen) * 2.2], { rotY, receiveShadow: true });
    addBox(scene, [0.65, 17.0, 15.2], concreteMat, [sx * STADIUM_DIMS.abHalfSpan, 21.7, sz * STADIUM_DIMS.abWingZ]);
    addBox(scene, [14.8, 17.0, 0.65], concreteMat, [sx * STADIUM_DIMS.cdWingX, 21.7, sz * STADIUM_DIMS.cdHalfSpan]);
  }
}

export function addCanopyAndScoreboards(
  scene: THREE.Scene,
  eventTitle: string
): { updateScoreboard: (nextTitle: string) => void } {
  const roofMat = new THREE.MeshLambertMaterial({ map: createRoofUndersideTexture(), color: "#ffffff", side: THREE.DoubleSide });
  const polyMat = new THREE.MeshStandardMaterial({ color: "#e0f2fe", transparent: true, opacity: 0.45, roughness: 0.18, metalness: 0.08, side: THREE.DoubleSide });
  const trussMat = new THREE.MeshLambertMaterial({ color: "#475569" });
  const colMat = new THREE.MeshLambertMaterial({ color: "#8a99ab" });
  const floodMat = new THREE.MeshStandardMaterial({ color: "#ffffff", emissive: new THREE.Color("#f8fafc"), emissiveIntensity: 1.5, roughness: 0.2 });

  const {
    abHalfSpan, cdHalfSpan, yRoofOuter: yOuter, yRoofMid: yMid, yRoofInner: yInner,
    roofOuterZ, roofMidZ, roofInnerZ, roofOuterX, roofMidX, roofInnerX,
    outerWallZ, outerWallX, cornerColX, cornerColZ, cornerInnerTrussX, cornerInnerTrussZ,
  } = STADIUM_DIMS;

  for (const s of [-1, 1] as const) {
    addRoofPanel(scene, [-abHalfSpan, yOuter, s * roofOuterZ], [abHalfSpan, yOuter, s * roofOuterZ], [abHalfSpan, yMid, s * roofMidZ], [-abHalfSpan, yMid, s * roofMidZ], roofMat, true);
    addRoofPanel(scene, [-abHalfSpan, yMid, s * roofMidZ], [abHalfSpan, yMid, s * roofMidZ], [abHalfSpan, yInner, s * roofInnerZ], [-abHalfSpan, yInner, s * roofInnerZ], polyMat, false);
    addRoofPanel(scene, [s * roofOuterX, yOuter, -cdHalfSpan], [s * roofOuterX, yOuter, cdHalfSpan], [s * roofMidX, yMid, cdHalfSpan], [s * roofMidX, yMid, -cdHalfSpan], roofMat, true);
    addRoofPanel(scene, [s * roofMidX, yMid, -cdHalfSpan], [s * roofMidX, yMid, cdHalfSpan], [s * roofInnerX, yInner, cdHalfSpan], [s * roofInnerX, yInner, -cdHalfSpan], polyMat, false);
  }
  for (const [sx, sz] of [[-1, -1], [1, -1], [-1, 1], [1, 1]] as const) {
    addRoofPanel(scene, [sx * abHalfSpan, yOuter, sz * roofOuterZ], [sx * roofOuterX, yOuter, sz * cdHalfSpan], [sx * roofMidX, yMid, sz * cdHalfSpan], [sx * abHalfSpan, yMid, sz * roofMidZ], roofMat, true);
    addRoofPanel(scene, [sx * abHalfSpan, yMid, sz * roofMidZ], [sx * roofMidX, yMid, sz * cdHalfSpan], [sx * roofInnerX, yInner, sz * cdHalfSpan], [sx * abHalfSpan, yInner, sz * roofInnerZ], polyMat, false);
  }

  const unitBoxGeo = new THREE.BoxGeometry(1, 1, 1);
  const mat4 = new THREE.Matrix4();
  const quat = new THREE.Quaternion();
  const euler = new THREE.Euler();
  const scale = new THREE.Vector3();
  const pos = new THREE.Vector3();

  const rimY = yInner - 0.12;
  const rimSegments: Array<[Vec3Tuple, Vec3Tuple]> = [
    [[-abHalfSpan, rimY, -roofInnerZ], [abHalfSpan, rimY, -roofInnerZ]], [[-abHalfSpan, rimY, roofInnerZ], [abHalfSpan, rimY, roofInnerZ]],
    [[-roofInnerX, rimY, -cdHalfSpan], [-roofInnerX, rimY, cdHalfSpan]], [[roofInnerX, rimY, -cdHalfSpan], [roofInnerX, rimY, cdHalfSpan]],
    [[-abHalfSpan, rimY, -roofInnerZ], [-roofInnerX, rimY, -cdHalfSpan]], [[abHalfSpan, rimY, -roofInnerZ], [roofInnerX, rimY, -cdHalfSpan]],
    [[-abHalfSpan, rimY, roofInnerZ], [-roofInnerX, rimY, cdHalfSpan]], [[abHalfSpan, rimY, roofInnerZ], [roofInnerX, rimY, cdHalfSpan]],
  ];
  for (const [p0, p1] of rimSegments) {
    addBox(scene, [Math.hypot(p1[0] - p0[0], p1[2] - p0[2]), 0.45, 0.45], trussMat, [(p0[0] + p1[0]) / 2, p0[1], (p0[2] + p1[2]) / 2], { rotY: -Math.atan2(p1[2] - p0[2], p1[0] - p0[0]) });
  }

  const ribs: Array<[Vec3Tuple, Vec3Tuple]> = [];
  for (let i = 0; i < 6; i++) {
    const x = -40.5 + i * 16.2;
    ribs.push([[x, yOuter - 0.5, -outerWallZ], [x, yInner - 0.5, -roofInnerZ]], [[x, yOuter - 0.5, outerWallZ], [x, yInner - 0.5, roofInnerZ]]);
  }
  for (let i = 0; i < 3; i++) {
    const z = -19.6 + i * 19.6;
    ribs.push([[-outerWallX, yOuter - 0.5, z], [-roofInnerX, yInner - 0.5, z]], [[outerWallX, yOuter - 0.5, z], [roofInnerX, yInner - 0.5, z]]);
  }
  for (const [sx, sz] of [[-1, -1], [1, -1], [-1, 1], [1, 1]] as const) {
    ribs.push(
      [[sx * abHalfSpan, yOuter - 0.5, sz * outerWallZ], [sx * abHalfSpan, yInner - 0.5, sz * roofInnerZ]],
      [[sx * cornerColX, yOuter - 0.5, sz * cornerColZ], [sx * cornerInnerTrussX, yInner - 0.5, sz * cornerInnerTrussZ]],
      [[sx * outerWallX, yOuter - 0.5, sz * cdHalfSpan], [sx * roofInnerX, yInner - 0.5, sz * cdHalfSpan]]
    );
  }

  const ribInst = new THREE.InstancedMesh(unitBoxGeo, trussMat, ribs.length);
  const upVec = new THREE.Vector3(0, 1, 0);
  const pOut = new THREE.Vector3();
  const pIn = new THREE.Vector3();
  const lookMat = new THREE.Matrix4();
  ribs.forEach(([outer, inner], i) => {
    pOut.set(...outer);
    pIn.set(...inner);
    quat.setFromRotationMatrix(lookMat.lookAt(pOut, pIn, upVec));
    placeInstance(ribInst, i, mat4, pos.copy(pOut).add(pIn).multiplyScalar(0.5), quat, scale.set(0.42, 0.85, pOut.distanceTo(pIn)));
  });
  ribInst.instanceMatrix.needsUpdate = true;
  scene.add(ribInst);

  const pods: Array<{ x: number; y: number; z: number; rx: number; rz: number; sx: number; sz: number }> = [];
  for (let x = -40.5; x <= 40.5; x += 16.2) {
    for (const s of [-1, 1] as const) pods.push({ x, y: 38.0, z: s * roofInnerZ, rx: s * 0.45, rz: 0, sx: 3.2, sz: 0.65 });
  }
  for (let z = -19.6; z <= 19.6; z += 19.6) {
    for (const s of [-1, 1] as const) pods.push({ x: s * roofInnerX, y: 38.0, z, rx: 0, rz: -s * 0.45, sx: 0.65, sz: 3.2 });
  }
  const podInst = new THREE.InstancedMesh(unitBoxGeo, floodMat, pods.length);
  pods.forEach((p, i) => {
    quat.setFromEuler(euler.set(p.rx, 0, p.rz));
    placeInstance(podInst, i, mat4, pos.set(p.x, p.y, p.z), quat, scale.set(p.sx, 0.5, p.sz));
  });
  podInst.instanceMatrix.needsUpdate = true;
  scene.add(podInst);

  const columnCoords: Array<[number, number]> = [];
  for (const x of [-49.5, -32.4, -16.2, 0, 16.2, 32.4, 49.5]) columnCoords.push([x, -outerWallZ], [x, outerWallZ]);
  for (const z of [-30.5, -15.2, 0, 15.2, 30.5]) columnCoords.push([-outerWallX, z], [outerWallX, z]);
  for (const [sx, sz] of [[-1, -1], [1, -1], [-1, 1], [1, 1]] as const) columnCoords.push([sx * cornerColX, sz * cornerColZ]);

  const colInst = new THREE.InstancedMesh(new THREE.CylinderGeometry(0.55, 0.65, yOuter, 10), colMat, columnCoords.length);
  colInst.castShadow = true;
  quat.identity();
  scale.set(1, 1, 1);
  columnCoords.forEach(([cx, cz], i) => placeInstance(colInst, i, mat4, pos.set(cx, yOuter / 2, cz), quat, scale));
  colInst.instanceMatrix.needsUpdate = true;
  scene.add(colInst);

  const scoreboardTexture = createScoreboardTexture(eventTitle);
  const screenMat = new THREE.MeshStandardMaterial({
    map: scoreboardTexture, emissiveMap: scoreboardTexture,
    emissive: new THREE.Color("#ffffff"), emissiveIntensity: 0.72, roughness: 0.35,
  });
  const housingMat = new THREE.MeshLambertMaterial({ color: "#3b4a5e" });
  const housingGeo = new THREE.BoxGeometry(0.9, 5.6, 22);
  const screenGeo = new THREE.PlaneGeometry(21.2, 5.0);
  const hangerGeo = new THREE.BoxGeometry(0.32, 3.8, 0.32);

  for (const xSign of [-1, 1] as const) {
    const boardX = xSign * STADIUM_DIMS.scoreboardX;
    addMesh(scene, housingGeo, housingMat, [boardX, 32.0, 0]);
    addMesh(scene, screenGeo, screenMat, [boardX - xSign * 0.48, 32.0, 0], { rotY: xSign < 0 ? Math.PI / 2 : -Math.PI / 2 });
    addMesh(scene, hangerGeo, housingMat, [boardX, 36.6, -7.2]);
    addMesh(scene, hangerGeo, housingMat, [boardX, 36.6, 7.2]);
  }

  let currentTitle = eventTitle;
  return {
    updateScoreboard: (nextTitle: string) => {
      if (nextTitle === currentTitle) return;
      currentTitle = nextTitle;
      const nextTex = createScoreboardTexture(nextTitle);
      const prevTex = screenMat.map;
      screenMat.map = nextTex;
      screenMat.emissiveMap = nextTex;
      screenMat.needsUpdate = true;
      if (prevTex && prevTex !== nextTex) prevTex.dispose();
    },
  };
}
