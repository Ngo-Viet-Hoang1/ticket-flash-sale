import * as THREE from "three";
import { STADIUM_BLOCKS, resolveExactStepSeatPosition, type StandBlockSpec } from "./stadiumCamera";
import { createMergedSeatGeometry, createSteppedBowlGeometry, mergeBufferGeometries } from "./stadiumGeometry";
import { addArchitecturalEnclosureShell, addCanopyAndScoreboards, addPitchAndAccessories } from "./stadiumStructures";
import { createConcreteTexture, createRibbonTexture, createSkyDomeTexture } from "./stadiumTextures";

type StandGroupKey = "north" | "south" | "west" | "east" | "corners";
const STAND_GROUP_KEYS: readonly StandGroupKey[] = ["north", "south", "west", "east", "corners"];
const TEXTURE_KEYS = ["map", "emissiveMap", "alphaMap", "normalMap", "roughnessMap", "metalnessMap", "aoMap", "bumpMap", "envMap", "lightMap"] as const;

function getBlockGroupKey(block: StandBlockSpec): StandGroupKey {
  if (block.isCorner) return "corners";
  if (Math.abs(block.outZ) >= Math.abs(block.outX)) return block.outZ < 0 ? "north" : "south";
  return block.outX < 0 ? "west" : "east";
}

function addDaylightLighting(scene: THREE.Scene): void {
  scene.background = new THREE.Color("#7cb4e8");
  scene.fog = new THREE.FogExp2("#dbeaf7", 0.0003);
  scene.add(new THREE.HemisphereLight(0xf0f7ff, 0x7d997b, 1.08));

  const sunLight = new THREE.DirectionalLight(0xfff7e8, 1.55);
  sunLight.position.set(95, 118, 78);
  sunLight.castShadow = true;
  sunLight.shadow.mapSize.set(1024, 1024);
  sunLight.shadow.camera.left = -118;
  sunLight.shadow.camera.right = 118;
  sunLight.shadow.camera.top = 100;
  sunLight.shadow.camera.bottom = -100;
  sunLight.shadow.camera.near = 20;
  sunLight.shadow.camera.far = 320;
  sunLight.shadow.bias = -0.0005;
  sunLight.shadow.normalBias = 0.05;

  const fillLight = new THREE.DirectionalLight(0xd6e9ff, 0.52);
  fillLight.position.set(-90, 68, -80);
  fillLight.castShadow = false;

  const skyDome = new THREE.Mesh(
    new THREE.SphereGeometry(280, 32, 20),
    new THREE.MeshBasicMaterial({ map: createSkyDomeTexture(), side: THREE.BackSide, depthWrite: false, fog: false })
  );
  scene.add(sunLight, fillLight, skyDome);
}

function addStandsAndSeats(scene: THREE.Scene, concreteMat: THREE.Material): void {
  const aisleMat = new THREE.MeshLambertMaterial({ color: "#788799" });
  const nosingMat = new THREE.MeshLambertMaterial({ color: "#eab308" });
  const railMetalMat = new THREE.MeshLambertMaterial({ color: "#cbd5e1" });
  const railGlassMat = new THREE.MeshStandardMaterial({ color: "#bae6fd", transparent: true, opacity: 0.24, roughness: 0.14, metalness: 0.1 });

  const blocks = Object.values(STADIUM_BLOCKS);
  const groupedBlocks: Record<StandGroupKey, StandBlockSpec[]> = { north: [], south: [], west: [], east: [], corners: [] };

  const unitBoxGeo = new THREE.BoxGeometry(1, 1, 1);
  const aisleInst = new THREE.InstancedMesh(unitBoxGeo, aisleMat, blocks.length * 2);
  const nosingInst = new THREE.InstancedMesh(unitBoxGeo, nosingMat, blocks.length * 4);
  const railGlassInst = new THREE.InstancedMesh(unitBoxGeo, railGlassMat, blocks.length);
  const railTopInst = new THREE.InstancedMesh(unitBoxGeo, railMetalMat, blocks.length);

  const matrix = new THREE.Matrix4();
  const quat = new THREE.Quaternion();
  const euler = new THREE.Euler();
  const scale = new THREE.Vector3(1, 1, 1);
  const pos = new THREE.Vector3();
  const localVec = new THREE.Vector3();
  const setBox = (inst: THREE.InstancedMesh, idx: number, x: number, y: number, z: number, sx: number, sy: number, sz: number) =>
    inst.setMatrixAt(idx, matrix.compose(pos.set(x, y, z), quat, scale.set(sx, sy, sz)));

  let aisleIdx = 0;
  let nosingIdx = 0;
  let railIdx = 0;

  for (const block of blocks) {
    groupedBlocks[getBlockGroupKey(block)].push(block);
    const yaw = Math.atan2(block.outX, block.outZ);
    quat.setFromEuler(euler.set(0, yaw, 0));

    localVec.set(0, 0.36, 0.1).applyQuaternion(quat);
    setBox(railGlassInst, railIdx, block.frontX + localVec.x, block.yFront + localVec.y, block.frontZ + localVec.z, block.width - 0.3, 0.72, 0.04);
    localVec.set(0, 0.75, 0.1).applyQuaternion(quat);
    setBox(railTopInst, railIdx++, block.frontX + localVec.x, block.yFront + localVec.y, block.frontZ + localVec.z, block.width - 0.2, 0.06, 0.08);

    const slopeLen = Math.hypot(block.depth, block.yBack - block.yFront);
    const slopeAngle = Math.atan2(block.yBack - block.yFront, block.depth);
    const midDepth = block.depth / 2;
    const midY = (block.yFront + block.yBack) / 2;
    quat.setFromEuler(euler.set(-slopeAngle, yaw, 0, "YXZ"));

    for (const sideSign of [-1, 1] as const) {
      const lat = sideSign * (block.width / 2 + 0.32);
      const cx = block.frontX + block.outX * midDepth + block.tanX * lat;
      const cy = midY + 0.08;
      const cz = block.frontZ + block.outZ * midDepth + block.tanZ * lat;
      setBox(aisleInst, aisleIdx++, cx, cy, cz, 0.62, 0.35, slopeLen);
      for (const edgeSign of [-1, 1] as const) {
        localVec.set(edgeSign * 0.27, 0.185, 0).applyQuaternion(quat);
        setBox(nosingInst, nosingIdx++, cx + localVec.x, cy + localVec.y, cz + localVec.z, 0.055, 0.025, slopeLen);
      }
    }
  }

  aisleInst.instanceMatrix.needsUpdate = true;
  nosingInst.instanceMatrix.needsUpdate = true;
  railGlassInst.instanceMatrix.needsUpdate = true;
  railTopInst.instanceMatrix.needsUpdate = true;
  scene.add(aisleInst, nosingInst, railGlassInst, railTopInst);

  const seatGeo = createMergedSeatGeometry();
  const seatMat = new THREE.MeshLambertMaterial({ color: "#ffffff" });
  const clubBluePalette = ["#3569d6", "#2b5cc4", "#457ae3"];
  const tmpColor = new THREE.Color();
  scale.set(1, 1, 1);

  for (const groupKey of STAND_GROUP_KEYS) {
    const groupBlocks = groupedBlocks[groupKey];
    if (groupBlocks.length === 0) continue;

    const bowlMesh = new THREE.Mesh(mergeBufferGeometries(groupBlocks.map((b) => createSteppedBowlGeometry(b))), concreteMat);
    bowlMesh.castShadow = true;
    bowlMesh.receiveShadow = true;
    scene.add(bowlMesh);

    const seatsInst = new THREE.InstancedMesh(seatGeo, seatMat, groupBlocks.reduce((sum, b) => sum + b.rows * b.cols, 0));
    seatsInst.castShadow = false;
    seatsInst.receiveShadow = true;

    let seatIdx = 0;
    for (const block of groupBlocks) {
      quat.setFromEuler(euler.set(0, Math.atan2(block.outX, block.outZ), 0));
      for (let r = 0; r < block.rows; r++) {
        for (let c = 0; c < block.cols; c++) {
          const { x, treadY, z } = resolveExactStepSeatPosition(block, r, c);
          seatsInst.setMatrixAt(seatIdx, matrix.compose(pos.set(x, treadY, z), quat, scale));
          seatsInst.setColorAt(seatIdx, tmpColor.set(clubBluePalette[(r * 3 + c) % clubBluePalette.length]));
          seatIdx++;
        }
      }
    }

    seatsInst.count = seatIdx;
    seatsInst.instanceMatrix.needsUpdate = true;
    if (seatsInst.instanceColor) seatsInst.instanceColor.needsUpdate = true;
    seatsInst.computeBoundingSphere();
    scene.add(seatsInst);
  }
}

export interface StadiumSceneHandle {
  scene: THREE.Scene;
  updateScoreboard: (nextTitle: string) => void;
}

export function buildStadiumScene(eventTitle: string): StadiumSceneHandle {
  const scene = new THREE.Scene();

  const ribbonTexture = createRibbonTexture();
  const ledBoardMat = new THREE.MeshStandardMaterial({
    map: ribbonTexture, emissiveMap: ribbonTexture, emissive: new THREE.Color("#ffffff"), emissiveIntensity: 0.48, roughness: 0.4,
  });
  const concreteMat = new THREE.MeshLambertMaterial({ map: createConcreteTexture(), color: "#ffffff" });

  addDaylightLighting(scene);
  addPitchAndAccessories(scene, ledBoardMat);
  addStandsAndSeats(scene, concreteMat);
  addArchitecturalEnclosureShell(scene, concreteMat, ledBoardMat);
  const { updateScoreboard } = addCanopyAndScoreboards(scene, eventTitle);

  return { scene, updateScoreboard };
}

export function disposeStadiumScene(scene: THREE.Scene): void {
  const geometries = new Set<THREE.BufferGeometry>();
  const materials = new Set<THREE.Material>();
  const textures = new Set<THREE.Texture>();

  scene.traverse((obj) => {
    const renderable = obj as THREE.Object3D & { geometry?: THREE.BufferGeometry; material?: THREE.Material | THREE.Material[] };
    if (renderable.geometry) geometries.add(renderable.geometry);
    if (!renderable.material) return;

    const matList = Array.isArray(renderable.material) ? renderable.material : [renderable.material];
    for (const mat of matList) {
      materials.add(mat);
      const record = mat as unknown as Record<string, unknown>;
      for (const key of TEXTURE_KEYS) {
        const tex = record[key];
        if (tex && tex instanceof THREE.Texture) textures.add(tex);
      }
    }
  });

  if (scene.environment) {
    scene.environment.dispose();
    scene.environment = null;
  }
  for (const texture of textures) texture.dispose();
  for (const material of materials) material.dispose();
  for (const geometry of geometries) geometry.dispose();
  scene.clear();
}
