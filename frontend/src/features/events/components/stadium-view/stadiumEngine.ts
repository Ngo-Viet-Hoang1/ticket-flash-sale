import * as THREE from "three";
import { buildStadiumScene, disposeStadiumScene } from "./buildStadiumScene";
import type { SeatCameraPose } from "./stadiumCamera";

const MAX_PIXEL_RATIO = 1.5;
const CAMERA_NEAR = 0.25;
const CAMERA_FAR = 450;

export interface StadiumEngineInstance {
  renderer: THREE.WebGLRenderer;
  scene: THREE.Scene;
  camera: THREE.PerspectiveCamera;
  eventTitle: string;
  updateScoreboard: (nextTitle: string) => void;
  activeHost: HTMLElement | null;
  contextLost: boolean;
  cubeRenderTarget: THREE.WebGLCubeRenderTarget | null;
  cubeCamera: THREE.CubeCamera | null;
  viewerScene: THREE.Scene | null;
  bakedCubemapKey: string | null;
}

let singleton: StadiumEngineInstance | null = null;
const contextLostListeners = new Set<() => void>();
const contextLostHandlers = new WeakMap<StadiumEngineInstance, (event: Event) => void>();

export function isStadiumCanvasBusy(): boolean {
  return singleton !== null && singleton.activeHost !== null;
}

export function applyPoseToCamera(camera: THREE.PerspectiveCamera, pose: SeatCameraPose): void {
  camera.position.set(pose.position[0], pose.position[1], pose.position[2]);
  camera.fov = pose.defaultFov;
  camera.rotation.set(pose.defaultPitch, pose.defaultYaw, 0, "YXZ");
  camera.updateProjectionMatrix();
}

export function onStadiumContextLost(listener: () => void): () => void {
  contextLostListeners.add(listener);
  return () => {
    contextLostListeners.delete(listener);
  };
}

function destroyInstance(instance: StadiumEngineInstance): void {
  const handler = contextLostHandlers.get(instance);
  if (handler) {
    instance.renderer.domElement.removeEventListener("webglcontextlost", handler);
    contextLostHandlers.delete(instance);
  }
  disposeStadiumScene(instance.scene);
  instance.cubeRenderTarget?.dispose();
  instance.viewerScene?.clear();
  instance.cubeRenderTarget = null;
  instance.cubeCamera = null;
  instance.viewerScene = null;
  instance.bakedCubemapKey = null;
  instance.renderer.dispose();
  instance.renderer.domElement.parentElement?.removeChild(instance.renderer.domElement);
  instance.activeHost = null;
  if (singleton === instance) singleton = null;
}

export function acquireStadiumEngine(eventTitle: string): StadiumEngineInstance | null {
  if (singleton && !singleton.contextLost) {
    if (singleton.eventTitle !== eventTitle) {
      singleton.updateScoreboard(eventTitle);
      singleton.eventTitle = eventTitle;
      singleton.bakedCubemapKey = null;
    }
    return singleton;
  }
  if (singleton?.contextLost) destroyInstance(singleton);

  let renderer: THREE.WebGLRenderer;
  try {
    renderer = new THREE.WebGLRenderer({ antialias: true, powerPreference: "high-performance", preserveDrawingBuffer: false });
  } catch {
    return null;
  }

  renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, MAX_PIXEL_RATIO));
  renderer.toneMapping = THREE.ACESFilmicToneMapping;
  renderer.toneMappingExposure = 1.02;
  renderer.shadowMap.enabled = true;
  renderer.shadowMap.type = THREE.PCFShadowMap;
  renderer.shadowMap.autoUpdate = false;
  renderer.shadowMap.needsUpdate = true;

  const { scene, updateScoreboard } = buildStadiumScene(eventTitle);
  const camera = new THREE.PerspectiveCamera(56, 16 / 9, CAMERA_NEAR, CAMERA_FAR);
  camera.rotation.order = "YXZ";

  const canvas = renderer.domElement;
  canvas.style.display = "block";
  canvas.style.width = "100%";
  canvas.style.height = "100%";

  const instance: StadiumEngineInstance = {
    renderer, scene, camera, eventTitle, updateScoreboard,
    activeHost: null, contextLost: false,
    cubeRenderTarget: null, cubeCamera: null, viewerScene: null, bakedCubemapKey: null,
  };

  const handleContextLost = (event: Event) => {
    event.preventDefault();
    instance.contextLost = true;
    destroyInstance(instance);
    for (const fn of contextLostListeners) fn();
  };

  canvas.addEventListener("webglcontextlost", handleContextLost);
  contextLostHandlers.set(instance, handleContextLost);

  singleton = instance;
  return instance;
}

export function attachStadiumCanvas(engine: StadiumEngineInstance, container: HTMLElement): void {
  engine.activeHost = container;
  if (engine.renderer.domElement.parentElement !== container) {
    container.appendChild(engine.renderer.domElement);
  }
  const width = Math.max(Math.round(container.clientWidth), 1);
  const height = Math.max(Math.round(container.clientHeight), 1);
  engine.camera.aspect = width / height;
  engine.camera.updateProjectionMatrix();
  engine.renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, MAX_PIXEL_RATIO));
  engine.renderer.setSize(width, height, false);
}

export function detachStadiumCanvas(engine: StadiumEngineInstance, container: HTMLElement): void {
  if (engine.activeHost !== container || engine.renderer.domElement.parentElement !== container) return;
  container.removeChild(engine.renderer.domElement);
  engine.activeHost = null;
}

export function bakeSeatCubemap(engine: StadiumEngineInstance, pose: SeatCameraPose): void {
  const poseKey = `${engine.eventTitle}|${pose.position[0].toFixed(3)}|${pose.position[1].toFixed(3)}|${pose.position[2].toFixed(3)}`;
  if (engine.bakedCubemapKey === poseKey && engine.cubeRenderTarget && engine.viewerScene) return;

  if (!engine.cubeRenderTarget || !engine.cubeCamera || !engine.viewerScene) {
    const supportsHalfFloat =
      engine.renderer.capabilities.isWebGL2 &&
      (engine.renderer.extensions.has("EXT_color_buffer_half_float") ||
        engine.renderer.extensions.has("EXT_color_buffer_float"));
    const cubeSize =
      engine.renderer.capabilities.isWebGL2 &&
      engine.renderer.capabilities.maxTextureSize >= 4096 &&
      window.innerWidth >= 1024
        ? 1536
        : 1024;

    const cubeRT = new THREE.WebGLCubeRenderTarget(cubeSize, {
      type: supportsHalfFloat ? THREE.HalfFloatType : THREE.UnsignedByteType,
      generateMipmaps: true,
      minFilter: THREE.LinearMipmapLinearFilter,
      magFilter: THREE.LinearFilter,
    });
    const viewerScene = new THREE.Scene();
    viewerScene.background = cubeRT.texture;
    engine.cubeRenderTarget = cubeRT;
    engine.cubeCamera = new THREE.CubeCamera(CAMERA_NEAR, CAMERA_FAR, cubeRT);
    engine.viewerScene = viewerScene;
  }

  engine.cubeCamera.position.set(pose.position[0], pose.position[1], pose.position[2]);
  engine.cubeCamera.update(engine.renderer, engine.scene);
  engine.bakedCubemapKey = poseKey;
}

export function renderInteractiveFrame(engine: StadiumEngineInstance, highQuality = false): void {
  if (!highQuality && engine.viewerScene && engine.bakedCubemapKey) {
    engine.renderer.render(engine.viewerScene, engine.camera);
    return;
  }
  engine.renderer.render(engine.scene, engine.camera);
}

export function captureSeatPreview(pose: SeatCameraPose, eventTitle: string): string | null {
  const engine = acquireStadiumEngine(eventTitle);
  if (!engine || engine.activeHost !== null) return null;

  engine.renderer.setPixelRatio(1);
  engine.renderer.setSize(480, 270, false);
  engine.camera.aspect = 480 / 270;
  applyPoseToCamera(engine.camera, pose);
  engine.renderer.render(engine.scene, engine.camera);
  return engine.renderer.domElement.toDataURL("image/webp", 0.82);
}
