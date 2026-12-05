import * as CANNON from 'cannon-es';
import {
  AmbientLight,
  CanvasTexture,
  DirectionalLight,
  Mesh,
  MeshStandardMaterial,
  PerspectiveCamera,
  PlaneGeometry,
  Quaternion,
  SRGBColorSpace,
  Scene,
  ShadowMaterial,
  Vector3,
  WebGLRenderer,
} from 'three';
import type { DicePattern } from '../../core/dice-style';
import { RoundedBoxGeometry } from 'three/examples/jsm/geometries/RoundedBoxGeometry.js';

/**
 * 3D-Würfel für die Kampfansicht (F-66, E-36): Der Wurf wird vorab mit cannon-es simuliert, danach mit three.js
 * abgespielt. Das Ergebnis bestimmt allein der Server (AGENTS.md §1.6): Nach der Simulation wird nur die Beschriftung
 * des Würfels so gedreht, dass die oben liegende Fläche den Serverwert zeigt. Zufall hier ist reine Darstellung.
 */

/** Lokale Flächennormalen je Augenzahl; Reihenfolge der Materialien wie bei `BoxGeometry`: +x, −x, +y, −y, +z, −z. */
const FACE_VALUES = [1, 6, 2, 5, 3, 4] as const; // Gegenüberliegende Seiten ergeben 7
const NORMALS = [
  new Vector3(1, 0, 0),
  new Vector3(-1, 0, 0),
  new Vector3(0, 1, 0),
  new Vector3(0, -1, 0),
  new Vector3(0, 0, 1),
  new Vector3(0, 0, -1),
];

export function normalOf(value: number): Vector3 {
  return NORMALS[FACE_VALUES.indexOf(value as (typeof FACE_VALUES)[number])].clone();
}

/** Augenzahl der Fläche, die bei dieser Lage nach oben zeigt. */
export function topValue(q: { x: number; y: number; z: number; w: number }): number {
  const rotation = new Quaternion(q.x, q.y, q.z, q.w);
  let best = 0;
  let bestY = -Infinity;
  NORMALS.forEach((n, i) => {
    const y = n.clone().applyQuaternion(rotation).y;
    if (y > bestY) {
      bestY = y;
      best = i;
    }
  });
  return FACE_VALUES[best];
}

/**
 * Drehung der Beschriftung gegen den Körper: Die Fläche mit `value` liegt danach dort, wo die Simulation die Fläche
 * `landed` nach oben gebracht hat. Achse auf Achse ergibt immer eine Würfeldrehung (90° oder 180°).
 */
export function relabel(value: number, landed: number): Quaternion {
  return new Quaternion().setFromUnitVectors(normalOf(value), normalOf(landed));
}

export interface DieSpec {
  value: number;
  /** Seite, von der geworfen wird. */
  from: 'left' | 'right';
  face: string;
  pip: string;
  pattern?: DicePattern;
}

interface Frame {
  p: [number, number, number];
  q: [number, number, number, number];
}

const STEP = 1 / 60;
const MAX_STEPS = 6 * 60;

/** Wirft die Würfel in einer Schachtel `halfW` × `halfD` und zeichnet jede Lage bis zum Stillstand auf. */
export function simulate(
  dice: readonly Pick<DieSpec, 'from'>[],
  halfW: number,
  halfD: number,
  random: () => number = Math.random,
): Frame[][] {
  const world = new CANNON.World({ gravity: new CANNON.Vec3(0, -30, 0), allowSleep: true });
  const material = new CANNON.Material();
  world.addContactMaterial(
    new CANNON.ContactMaterial(material, material, { friction: 0.25, restitution: 0.35 }),
  );
  const wall = (normal: CANNON.Vec3, offset: number) => {
    const body = new CANNON.Body({ mass: 0, material, shape: new CANNON.Plane() });
    body.quaternion.setFromVectors(new CANNON.Vec3(0, 0, 1), normal);
    body.position.copy(normal.scale(-offset));
    world.addBody(body);
  };
  wall(new CANNON.Vec3(0, 1, 0), 0);
  wall(new CANNON.Vec3(-1, 0, 0), halfW);
  wall(new CANNON.Vec3(1, 0, 0), halfW);
  wall(new CANNON.Vec3(0, 0, -1), halfD);
  wall(new CANNON.Vec3(0, 0, 1), halfD);

  const spread = (k: number) => (random() - 0.5) * k;
  const bodies = dice.map((d, i) => {
    const side = d.from === 'left' ? -1 : 1;
    const body = new CANNON.Body({
      mass: 1,
      material,
      shape: new CANNON.Box(new CANNON.Vec3(0.5, 0.5, 0.5)),
      position: new CANNON.Vec3(side * (halfW - 1), 2.5 + i * 0.4, (i - 1) * 1.3 + spread(0.6)),
      velocity: new CANNON.Vec3(-side * (7 + random() * 5), 2 + random() * 2, spread(4)),
      angularVelocity: new CANNON.Vec3(spread(30), spread(30), spread(30)),
      sleepSpeedLimit: 0.15,
      sleepTimeLimit: 0.3,
    });
    body.quaternion.setFromEuler(random() * 6.3, random() * 6.3, random() * 6.3);
    world.addBody(body);
    return body;
  });

  const frames: Frame[][] = bodies.map(() => []);
  for (let n = 0; n < MAX_STEPS; n++) {
    world.step(STEP);
    bodies.forEach((b, i) =>
      frames[i].push({
        p: [b.position.x, b.position.y, b.position.z],
        q: [b.quaternion.x, b.quaternion.y, b.quaternion.z, b.quaternion.w],
      }),
    );
    if (bodies.every((b) => b.sleepState === CANNON.Body.SLEEPING)) {
      break;
    }
  }
  return frames;
}

/** Augen auf einer Fläche, Positionen im 3×3-Raster wie bei den 2D-Würfeln. */
const PIPS: Record<number, [number, number][]> = {
  1: [[1, 1]],
  2: [
    [0, 0],
    [2, 2],
  ],
  3: [
    [0, 0],
    [1, 1],
    [2, 2],
  ],
  4: [
    [0, 0],
    [2, 0],
    [0, 2],
    [2, 2],
  ],
  5: [
    [0, 0],
    [2, 0],
    [1, 1],
    [0, 2],
    [2, 2],
  ],
  6: [
    [0, 0],
    [2, 0],
    [0, 1],
    [2, 1],
    [0, 2],
    [2, 2],
  ],
};

/** Augenfarbe (`#rrggbb`) halb durchsichtig: Muster heben sich auf hellen wie dunklen Flächen leicht ab. */
function tint(pip: string, alpha: number): string {
  const n = parseInt(pip.slice(1), 16);
  return `rgba(${n >> 16},${(n >> 8) & 255},${n & 255},${alpha})`;
}

/** Muster auf eine Fläche zeichnen; die Augen kommen danach mit Rand, damit sie auf jedem Muster lesbar bleiben. */
function drawPattern(
  ctx: CanvasRenderingContext2D,
  size: number,
  pattern: DicePattern,
  pip: string,
  value: number,
) {
  const step = size / 8;
  ctx.strokeStyle = ctx.fillStyle = tint(pip, 0.22);
  ctx.lineWidth = size / 40;
  switch (pattern) {
    case 'stripes':
      for (let x = -size; x < size * 2; x += step) {
        ctx.beginPath();
        ctx.moveTo(x, 0);
        ctx.lineTo(x + size, size);
        ctx.stroke();
      }
      break;
    case 'dots':
      for (let y = step / 2; y < size; y += step) {
        for (let x = step / 2; x < size; x += step) {
          ctx.beginPath();
          ctx.arc(x, y, size / 70, 0, Math.PI * 2);
          ctx.fill();
        }
      }
      break;
    case 'cross':
      for (let x = -size; x < size * 2; x += step) {
        ctx.beginPath();
        ctx.moveTo(x, 0);
        ctx.lineTo(x + size, size);
        ctx.moveTo(x + size, 0);
        ctx.lineTo(x, size);
        ctx.stroke();
      }
      break;
    case 'grid':
      for (let x = step; x < size; x += step) {
        ctx.beginPath();
        ctx.moveTo(x, 0);
        ctx.lineTo(x, size);
        ctx.moveTo(0, x);
        ctx.lineTo(size, x);
        ctx.stroke();
      }
      break;
    case 'wave':
      for (let y = step / 2; y < size; y += step) {
        ctx.beginPath();
        for (let x = 0; x <= size; x += 4) {
          ctx.lineTo(x, y + Math.sin((x / size) * Math.PI * 6) * step * 0.25);
        }
        ctx.stroke();
      }
      break;
    case 'marble': {
      // feste Adern je Augenzahl, damit jeder Wurf gleich aussieht
      let seed = value * 7919;
      const rnd = () => (seed = (seed * 16807) % 2147483647) / 2147483647;
      ctx.lineWidth = size / 90;
      for (let i = 0; i < 5; i++) {
        ctx.beginPath();
        let x = rnd() * size;
        let y = 0;
        ctx.moveTo(x, y);
        while (y < size) {
          x += (rnd() - 0.5) * step;
          y += step / 3;
          ctx.lineTo(x, y);
        }
        ctx.stroke();
      }
      break;
    }
    case 'metal': {
      const g = ctx.createLinearGradient(0, 0, size, size);
      g.addColorStop(0, 'rgba(255,255,255,0.35)');
      g.addColorStop(0.5, 'rgba(255,255,255,0)');
      g.addColorStop(1, 'rgba(0,0,0,0.25)');
      ctx.fillStyle = g;
      ctx.fillRect(0, 0, size, size);
      break;
    }
    case 'solid':
      break;
  }
}

function faceTexture(value: number, die: DieSpec, anisotropy: number): CanvasTexture {
  const size = 512; // 128 px wirkten schon im Viertelfenster unscharf
  const canvas = document.createElement('canvas');
  canvas.width = canvas.height = size;
  const ctx = canvas.getContext('2d')!;
  ctx.fillStyle = die.face;
  ctx.fillRect(0, 0, size, size);
  drawPattern(ctx, size, die.pattern ?? 'solid', die.pip, value);
  for (const [cx, cy] of PIPS[value]) {
    ctx.beginPath();
    ctx.arc(size * (0.25 + cx * 0.25), size * (0.25 + cy * 0.25), size * 0.09, 0, Math.PI * 2);
    ctx.fillStyle = die.pip;
    ctx.fill();
    ctx.lineWidth = size / 64;
    ctx.strokeStyle = die.face; // Rand trennt die Augen vom Muster
    ctx.stroke();
  }
  const texture = new CanvasTexture(canvas);
  texture.colorSpace = SRGBColorSpace;
  texture.anisotropy = anisotropy;
  return texture;
}

/** Kamerahöhe über dem Tisch: 16 ließ die Würfel nur ~45 px groß und damit unscharf wirken (Feedback 05.12.2026). */
const CAMERA_HEIGHT = 11;

/** Eine Bühne je Kampfansicht; `play` kann mehrfach laufen, `dispose` gibt alle GPU-Ressourcen frei. */
export class DiceScene {
  private readonly renderer: WebGLRenderer;
  private readonly scene = new Scene();
  private readonly camera = new PerspectiveCamera(32, 1, 0.1, 100);
  private readonly geometry = new RoundedBoxGeometry(1, 1, 1, 4, 0.12);
  private readonly floor = new Mesh(
    new PlaneGeometry(60, 60),
    new ShadowMaterial({ opacity: 0.22 }),
  );
  private readonly sun = new DirectionalLight(0xffffff, 2.2);
  private meshes: Mesh[] = [];
  private frame = 0;
  private finish: (() => void) | undefined;
  private readonly anisotropy: number;

  constructor(private readonly canvas: HTMLCanvasElement) {
    this.renderer = new WebGLRenderer({ canvas, alpha: true, antialias: true });
    this.renderer.setPixelRatio(Math.min(devicePixelRatio, 3));
    this.anisotropy = this.renderer.capabilities.getMaxAnisotropy();
    this.renderer.shadowMap.enabled = true;
    this.camera.position.set(0, CAMERA_HEIGHT, CAMERA_HEIGHT * 0.45);
    this.camera.lookAt(0, 0, 0);
    this.scene.add(new AmbientLight(0xffffff, 1.6));
    const sun = this.sun;
    sun.position.set(-4, 12, 6);
    sun.castShadow = true;
    sun.shadow.camera.left = sun.shadow.camera.bottom = -12;
    sun.shadow.camera.right = sun.shadow.camera.top = 12;
    this.scene.add(sun);
    const floor = this.floor;
    floor.rotation.x = -Math.PI / 2;
    floor.receiveShadow = true;
    this.scene.add(floor);
  }

  /** Spielt einen Wurf ab; endet, wenn alle Würfel liegen (plus kurzer Halt) oder `stop` gerufen wird. */
  play(dice: readonly DieSpec[], random: () => number = Math.random): Promise<void> {
    this.stop();
    const { clientWidth: w, clientHeight: h } = this.canvas;
    if (w === 0 || h === 0) {
      return Promise.resolve(); // nicht sichtbar: nichts abzuspielen
    }
    this.renderer.setSize(w, h, false);
    this.camera.aspect = w / h;
    this.camera.updateProjectionMatrix();
    // Sichtbare Bodenfläche: Höhe der Kamera mal halber Öffnungswinkel, etwas Rand für die Würfel
    const halfD = Math.tan(((this.camera.fov / 2) * Math.PI) / 180) * CAMERA_HEIGHT * 0.75;
    const halfW = halfD * this.camera.aspect;
    const frames = simulate(dice, halfW, halfD, random);

    this.meshes = dice.map((d, i) => {
      const materials = FACE_VALUES.map(
        (v) =>
          new MeshStandardMaterial({
            map: faceTexture(v, d, this.anisotropy),
            roughness: d.pattern === 'metal' ? 0.25 : 0.45,
            metalness: d.pattern === 'metal' ? 0.5 : 0,
          }),
      );
      const mesh = new Mesh(this.geometry, materials);
      mesh.castShadow = true;
      const last = frames[i][frames[i].length - 1].q;
      const landed = topValue({ x: last[0], y: last[1], z: last[2], w: last[3] });
      mesh.userData['relabel'] = relabel(d.value, landed);
      this.scene.add(mesh);
      return mesh;
    });

    const total = Math.max(...frames.map((f) => f.length));
    const start = performance.now();
    return new Promise((resolve) => {
      this.finish = resolve;
      const tick = (now: number) => {
        try {
          this.draw(now, start, total, frames);
        } catch {
          this.stop(); // z. B. WebGL-Kontext verloren: Wurf beenden statt hängen
          return;
        }
        if (now - start < total * STEP * 1000 + 500) {
          this.frame = requestAnimationFrame(tick);
        } else {
          this.stop();
        }
      };
      this.frame = requestAnimationFrame(tick);
    });
  }

  private draw(now: number, start: number, total: number, frames: Frame[][]): void {
    // rAF-Zeitstempel kann vor `start` liegen
    const n = Math.max(0, Math.min(total - 1, Math.floor((now - start) / (STEP * 1000))));
    this.meshes.forEach((mesh, i) => {
      const f = frames[i][Math.min(n, frames[i].length - 1)];
      mesh.position.set(f.p[0], f.p[1], f.p[2]);
      mesh.quaternion
        .set(f.q[0], f.q[1], f.q[2], f.q[3])
        .multiply(mesh.userData['relabel'] as Quaternion);
    });
    this.renderer.render(this.scene, this.camera);
  }

  /** Bricht einen laufenden Wurf ab und räumt die Würfel weg. */
  stop(): void {
    cancelAnimationFrame(this.frame);
    for (const mesh of this.meshes) {
      this.scene.remove(mesh);
      for (const m of mesh.material as MeshStandardMaterial[]) {
        m.map?.dispose();
        m.dispose();
      }
    }
    this.meshes = [];
    this.renderer.clear();
    const finish = this.finish;
    this.finish = undefined;
    finish?.();
  }

  dispose(): void {
    this.stop();
    this.geometry.dispose();
    this.floor.geometry.dispose();
    this.floor.material.dispose();
    this.sun.shadow.dispose();
    this.renderer.dispose();
    this.renderer.forceContextLoss(); // Browser erlauben nur wenige WebGL-Kontexte gleichzeitig
  }
}
