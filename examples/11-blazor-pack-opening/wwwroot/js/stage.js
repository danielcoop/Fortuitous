// The pack-opening stage. One three.js scene: a foil pack floating under a spotlight that you
// tear open with a swipe, a rarity-scaled reveal for each card, and a grid of the whole pack at
// the end that you can orbit around. Blazor drives it through the exported functions; it calls back into .NET only to
// ask for an opening and to report what has been revealed.
//
// What is in the pack is decided on the server by Fortuitous before the first card moves. All
// of this is presentation — the reveal order, the drama, the tease — which is exactly the part
// the library deliberately has no opinion about.
import * as THREE from 'three';
import { EffectComposer } from 'three/addons/postprocessing/EffectComposer.js';
import { RenderPass } from 'three/addons/postprocessing/RenderPass.js';
import { UnrealBloomPass } from 'three/addons/postprocessing/UnrealBloomPass.js';
import { OutputPass } from 'three/addons/postprocessing/OutputPass.js';
import {
    CARD_W, CARD_H, CARD_T, RANK_COLOURS, palette, Tweens, ease, roundedRectShape, roundedRectGeometry,
    canvasTexture, softDotTexture, raysTexture, textSprite, disposeTree, rand, clamp, damp,
} from './kit.js';
import {
    ART_WINDOW, FULL_ART_WINDOW, isFullArt, drawCardFace, drawFullArtBase, drawFullArtOverlay, drawCardBack,
    drawPackFront, drawPackBack, foilMaterial,
    PACK_W, PACK_H, PACK_LID, FACE_PX_W, FACE_PX_H,
} from './faces.js';
import { createArt } from './art.js';
import { createBackdrop } from './backdrop.js';
import * as sfx from './sfx.js';

const FLIP_Y = new THREE.Quaternion().setFromAxisAngle(new THREE.Vector3(0, 1, 0), Math.PI);
const GRID_GAP = 0.4;
const ORBIT_PITCH_LIMIT = 1.35;
const ORBIT_MIN_DIST = 6;
const ORBIT_MAX_DIST = 60;

export function createStage(host, dotnet) {
    return new Stage(host, dotnet);
}

// ---------------------------------------------------------------------------------------------

class Stage {
    constructor(host, dotnet) {
        this.host = host;
        this.dotnet = dotnet;
        this.flashEl = host.querySelector('.stage-flash');
        this.vignetteEl = host.querySelector('.stage-vignette');
        this.tweens = new Tweens();
        this.cards = [];
        this.debris = [];
        this.effects = [];
        this.phase = 'loading';
        this.queue = Promise.resolve();
        this.pointer = new THREE.Vector2(0, 0);
        this.pointerPx = { x: 0, y: 0 };
        this.drag = null;
        this.shake = 0;
        this.time = 0;

        this.initRenderer();
        this.initScene();
        this.initInput();
        this.resize();
        this.clock = new THREE.Clock();
        this.frame = this.frame.bind(this);
        this.raf = requestAnimationFrame(this.frame);
    }

    // ----- setup -----------------------------------------------------------------------------

    initRenderer() {
        const r = new THREE.WebGLRenderer({ antialias: true, powerPreference: 'high-performance' });
        r.setPixelRatio(Math.min(window.devicePixelRatio, 2));
        r.shadowMap.enabled = true;
        r.shadowMap.type = THREE.PCFSoftShadowMap;
        r.toneMapping = THREE.ACESFilmicToneMapping;
        r.toneMappingExposure = 1.05;
        r.domElement.className = 'stage-canvas';
        this.host.prepend(r.domElement);
        this.renderer = r;

        this.scene = new THREE.Scene();
        this.scene.background = new THREE.Color('#07060a');
        this.scene.fog = new THREE.Fog('#07060a', 45, 110);
        this.camera = new THREE.PerspectiveCamera(40, 1, 0.5, 320);
        // A camera that is never rendered: lookAt on a camera points -Z at the target, which is
        // the convention every anchor below is written in.
        this.rig = new THREE.PerspectiveCamera();
        this.scene.add(this.rig);

        this.composer = new EffectComposer(r);
        this.composer.addPass(new RenderPass(this.scene, this.camera));
        this.bloom = new UnrealBloomPass(new THREE.Vector2(256, 256), 0.5, 0.5, 1.0);
        this.bloomBase = 0.5;
        this.composer.addPass(this.bloom);
        this.composer.addPass(new OutputPass());

        this.resizeObserver = new ResizeObserver(() => this.resize());
        this.resizeObserver.observe(this.host);
    }

    initScene() {
        const s = this.scene;

        // Reflections for the foil wrapper and the metal edges come from the backdrop: see setBackdrop.
        this.environments = new Map();

        this.hemi = new THREE.HemisphereLight('#b8b0ff', '#100a08', 0.6);
        s.add(this.hemi);
        const key = new THREE.SpotLight('#fff2e0', 150, 40, 0.62, 0.65, 1.6);
        key.position.set(1.5, 17, 7);
        key.target.position.set(0, 0, 0.5);
        key.castShadow = true;
        key.shadow.mapSize.set(2048, 2048);
        key.shadow.bias = -0.0004;
        key.shadow.normalBias = 0.02;
        s.add(key, key.target);
        this.rimL = new THREE.PointLight('#ff7a2f', 60, 30, 1.5);
        this.rimL.position.set(-10, 5, -3);
        this.rimR = new THREE.PointLight('#ffb347', 50, 30, 1.5);
        this.rimR.position.set(10, 5, -3);
        s.add(this.rimL, this.rimR);
        this.revealLight = new THREE.PointLight('#ffffff', 0, 14, 1.4);
        s.add(this.revealLight);

        // Spark particles for tears and reveals: one pooled system.
        this.sparks = new Sparks(1600);
        s.add(this.sparks.points);

        // Shared card geometry and the card back.
        const shape = roundedRectShape(CARD_W, CARD_H, 0.13);
        this.geo = {
            face: roundedRectGeometry(CARD_W, CARD_H, 0.13),
            edge: new THREE.ExtrudeGeometry(shape, { depth: CARD_T, bevelEnabled: false, curveSegments: 6 }).translate(0, 0, -CARD_T / 2),
            art: new THREE.PlaneGeometry(ART_WINDOW.w, ART_WINDOW.h),
            fullArt: roundedRectGeometry(FULL_ART_WINDOW.w, FULL_ART_WINDOW.h, 0.07),
        };
        this.backTexture = canvasTexture(drawCardBack());
        this.backTexture.userData.shared = true;
        this.backMaterial = new THREE.MeshStandardMaterial({ map: this.backTexture, roughness: 0.45, metalness: 0.15 });
    }

    initInput() {
        const el = this.renderer.domElement;
        this.raycaster = new THREE.Raycaster();
        this.onDown = (e) => this.pointerDown(e);
        this.onMove = (e) => this.pointerMove(e);
        this.onUp = (e) => this.pointerUp(e);
        this.onKey = (e) => {
            if (e.key === 'Escape' && this.inspected) this.endInspect();
            if ((e.key === ' ' || e.key === 'Enter') && this.phase === 'reveal' && !e.target.closest?.('input,button')) {
                e.preventDefault();
                this.revealTop();
            }
        };
        this.onWheel = (e) => {
            if (!this.canOrbit()) return;
            e.preventDefault();
            this.orbit.dist = clamp(this.orbit.dist * Math.exp(e.deltaY * 0.001), ORBIT_MIN_DIST, ORBIT_MAX_DIST);
        };
        el.addEventListener('pointerdown', this.onDown);
        el.addEventListener('wheel', this.onWheel, { passive: false });
        window.addEventListener('pointermove', this.onMove);
        window.addEventListener('pointerup', this.onUp);
        window.addEventListener('keydown', this.onKey);
        el.addEventListener('contextmenu', (e) => e.preventDefault());
    }

    resize() {
        const w = Math.max(1, this.host.clientWidth);
        const h = Math.max(1, this.host.clientHeight);
        this.renderer.setSize(w, h, false);
        this.composer.setSize(w, h);
        this.camera.aspect = w / h;
        this.camera.updateProjectionMatrix();

        // The home view: far enough back that a row of cards fits at any aspect. Everything up to
        // the grid is anchored to this view; the grid is where the camera is let off the leash.
        const halfV = THREE.MathUtils.degToRad(this.camera.fov / 2);
        const needWidth = 17;
        this.homeDist = clamp(needWidth / 2 / (Math.tan(halfV) * this.camera.aspect), 13, 34);
        this.homePitch = 0.3;
        this.lookTarget ??= new THREE.Vector3(0, 0.4, 0.9);
        if (!this.orbit) this.orbit = { yaw: 0, pitch: this.homePitch, dist: this.homeDist };
        else if (!this.canOrbit()) this.orbit.dist = this.homeDist;
        this.applyOrbit();
    }

    /** Places the camera rig on a sphere around the look target. */
    applyOrbit() {
        const { yaw, pitch, dist } = this.orbit;
        this.rig.position.set(Math.sin(yaw) * Math.cos(pitch), Math.sin(pitch), Math.cos(yaw) * Math.cos(pitch))
            .multiplyScalar(dist).add(this.lookTarget);
        this.rig.lookAt(this.lookTarget);
        this.rig.updateMatrixWorld(true);
    }

    canOrbit() {
        return this.phase === 'done' && !this.inspected;
    }

    /** Swings the camera back to the home view. */
    goHome(seconds = 0.6) {
        const from = { ...this.orbit };
        const yaw = Math.atan2(Math.sin(from.yaw), Math.cos(from.yaw));
        return this.tweens.to(seconds, (k) => {
            this.orbit.yaw = yaw * (1 - k);
            this.orbit.pitch = from.pitch + (this.homePitch - from.pitch) * k;
            this.orbit.dist = from.dist + (this.homeDist - from.dist) * k;
            this.applyOrbit();
        }, ease.inOut);
    }

    // ----- anchors relative to the camera rig ----------------------------------------------

    anchor(x, y, z) {
        return new THREE.Vector3(x, y, z).applyMatrix4(this.rig.matrixWorld);
    }

    facing(back = false) {
        const q = this.rig.quaternion.clone();
        return back ? q.multiply(FLIP_Y) : q;
    }

    // ----- public API (called from Blazor) -------------------------------------------------

    showPack(view) {
        this.queue = this.queue.then(() => this.doShowPack(view)).catch((e) => console.error(e));
    }

    autoTear() {
        if (this.phase !== 'pack' || !this.pack || this.pack.tearing) return;
        sfx.unlock();
        const start = this.pack.progress;
        if (start === 0) this.pack.beginTear(-PACK_W / 2, 1);
        this.pack.tearing = true;
        let last = start;
        this.tweens.to(0.7 * (1 - start), (k) => {
            const p = start + (1 - start) * k;
            if (p - last > 0.06) { sfx.rip(); last = p; this.tearSparks(); }
            this.setTear(p);
        }, ease.inOut).then(() => this.completeTear());
    }

    revealAll() {
        if (this.phase !== 'reveal' || this.revealingAll) return;
        this.revealingAll = true;
        (async () => {
            while (this.phase === 'reveal') {
                if (!this.busy) {
                    const ok = await this.revealTop(true);
                    if (!ok) break;
                } else {
                    await this.tweens.wait(0.05);
                }
            }
            this.revealingAll = false;
        })();
    }

    setMuted(muted) {
        sfx.setMuted(muted);
    }

    dispose() {
        cancelAnimationFrame(this.raf);
        this.resizeObserver.disconnect();
        this.renderer.domElement.removeEventListener('wheel', this.onWheel);
        window.removeEventListener('pointermove', this.onMove);
        window.removeEventListener('pointerup', this.onUp);
        window.removeEventListener('keydown', this.onKey);
        this.cards.forEach((c) => c.dispose());
        this.pack?.dispose();
        disposeTree(this.scene);
        for (const env of this.environments.values()) env.dispose();
        this.composer.dispose();
        this.renderer.dispose();
        this.renderer.domElement.remove();
    }

    setPhase(phase) {
        this.phase = phase;
        this.dotnet.invokeMethodAsync('OnPhaseChanged', phase).catch(() => { });
    }

    // ----- pack ----------------------------------------------------------------------------

    async doShowPack(view) {
        this.endInspect(true);
        this.setPhase('loading');
        this.packView = view;
        const p = palette(view.setId);
        this.rimL.color.set(p.accent);
        this.rimR.color.set(p.glow);
        this.setBackdrop(view.setId);

        // Clear the space: cards fly off, any unopened pack is put away.
        const leaving = this.cards.splice(0);
        if (leaving.length) sfx.whoosh();
        await Promise.all(leaving.map((card, i) => this.sweep(card, i)));
        if (this.pack) {
            const old = this.pack;
            this.pack = null;
            const from = old.root.position.clone();
            await this.tweens.to(0.35, (k) => { old.root.position.y = from.y + k * 10; old.root.rotation.z = k * 0.6; }, ease.in);
            old.dispose();
        }

        await this.goHome();

        const pack = new Pack(this, view);
        this.pack = pack;
        const target = this.anchor(0, 0.15, -9);
        pack.root.position.copy(target).add(new THREE.Vector3(0, 9, 0));
        pack.root.quaternion.copy(this.facing());
        pack.home = target;
        sfx.whoosh(0.6);
        await this.tweens.to(0.7, (k) => {
            pack.root.position.lerpVectors(target.clone().add(new THREE.Vector3(0, 9, 0)), target, k);
        }, ease.back);
        this.setPhase('pack');
    }

    /** Swaps the world around the stage for the set's own, behind a quick flash. */
    setBackdrop(setId) {
        if (this.backdropSet === setId) return;
        const first = !this.backdrop;
        this.backdropSet = setId;
        if (!first) this.flash(0.6);
        if (this.backdrop) {
            disposeTree(this.backdrop.group);
            this.backdrop.group.removeFromParent();
        }
        const b = createBackdrop(setId);
        this.backdrop = b;
        this.scene.add(b.group);
        this.scene.fog = b.fog;
        this.scene.background = b.background;
        this.hemi.color.set(b.hemi[0]);
        this.hemi.groundColor.set(b.hemi[1]);
        this.hemi.intensity = b.hemi[2];
        this.scene.environment = this.environmentFor(setId, b.reflections);
        this.scene.environmentIntensity = b.reflections.intensity;
    }

    /**
     * What the foil and metal reflect: a room in the backdrop's colours with a few softboxes,
     * so the wrapper picks up the sky in Skyreach and stays moody in Gloomwood. Built once per set.
     */
    environmentFor(setId, { surround, panels }) {
        if (this.environments.has(setId)) return this.environments.get(setId);
        const pmrem = new THREE.PMREMGenerator(this.renderer);
        const room = new THREE.Scene();
        room.add(new THREE.Mesh(new THREE.SphereGeometry(20, 16, 12), new THREE.MeshBasicMaterial({ color: surround, side: THREE.BackSide })));
        for (const [x, y, z, w, h, k] of [[0, 9, 0, 10, 4, 6], [-9, 3, 4, 3, 8, 2.5], [9, 3, -2, 3, 8, 2.5], [0, 2, 10, 12, 2, 1.5]]) {
            const panel = new THREE.Mesh(new THREE.PlaneGeometry(w, h), new THREE.MeshBasicMaterial({ color: new THREE.Color(panels).multiplyScalar(k), side: THREE.DoubleSide }));
            panel.position.set(x, y, z);
            panel.lookAt(0, 0, 0);
            room.add(panel);
        }
        const texture = pmrem.fromScene(room, 0.04).texture;
        pmrem.dispose();
        disposeTree(room);
        this.environments.set(setId, texture);
        return texture;
    }

    setTear(p) {
        const pack = this.pack;
        pack.progress = Math.max(pack.progress, p);
        const k = pack.progress;
        pack.tearGlow.position.x = pack.tearStart;
        pack.tearGlow.scale.x = pack.tearDir * Math.max(0.001, k * pack.tearFar / PACK_W);
        pack.lid.rotation.x = -k * 0.22;
        pack.lid.rotation.z = pack.tearDir * -k * 0.12;
        pack.lid.position.y = pack.lidY + k * 0.06;
    }

    tearSparks() {
        const pack = this.pack;
        const x = pack.tearStart + pack.tearDir * pack.progress * pack.tearFar;
        const point = new THREE.Vector3(x, PACK_H / 2 - PACK_LID, 0.1).applyMatrix4(pack.root.matrixWorld);
        this.sparks.emit(point, 14, [palette(pack.view.setId).glow, '#ffffff'], { speed: 3, life: 0.5, size: 1 });
    }

    async completeTear() {
        const pack = this.pack;
        if (!pack || this.phase !== 'pack') return;
        this.setPhase('opening');
        pack.tearing = false;
        sfx.pop();

        // The lid comes away and tumbles off.
        this.scene.attach(pack.lid);
        this.debris.push({
            obj: pack.lid, life: 1.6,
            vel: new THREE.Vector3(pack.tearDir * 3, 6, 1.5).applyQuaternion(this.rig.quaternion),
            spin: new THREE.Vector3(rand(-6, 6), rand(-6, 6), pack.tearDir * -8),
        });
        pack.tearGlow.visible = false;

        let opening;
        try {
            opening = await this.dotnet.invokeMethodAsync('OnRequestOpening');
        } catch (e) {
            console.error(e);
            this.setPhase('pack');
            return;
        }
        this.opening = opening;
        const best = Math.max(...opening.cards.map((c) => c.face.rank));

        // The tease: light leaks out of the open pack in the colour of the best card inside.
        const mouth = new THREE.Vector3(0, PACK_H / 2 - PACK_LID, 0).applyMatrix4(pack.root.matrixWorld);
        const leak = new THREE.Sprite(new THREE.SpriteMaterial({
            map: softDotTexture(), color: new THREE.Color(RANK_COLOURS[best]).multiplyScalar(best >= 2 ? 3 : 1.5),
            transparent: true, depthWrite: false, blending: THREE.AdditiveBlending,
        }));
        leak.position.copy(mouth);
        this.scene.add(leak);
        this.revealLight.position.copy(mouth).add(new THREE.Vector3(0, 0.5, 1));
        this.revealLight.color.set(RANK_COLOURS[best]);
        const shakeAmp = best >= 3 ? 0.06 : 0.02;
        const home = pack.root.position.clone();
        await this.tweens.to(0.5 + best * 0.15, (k) => {
            leak.scale.setScalar(1 + k * (2 + best));
            this.revealLight.intensity = k * (20 + best * 25);
            pack.root.position.copy(home).add(new THREE.Vector3(rand(-1, 1), rand(-1, 1), 0).multiplyScalar(shakeAmp * k));
        }, ease.in);
        this.sparks.emit(mouth, 40 + best * 30, [RANK_COLOURS[best], '#ffffff'], { speed: 4 + best, life: 0.9, size: 1.3, up: 3 });

        // Cards rise out of the pack and settle into a face-down stack.
        const n = opening.cards.length;
        const stackBase = this.anchor(0, -0.4, -8.2);
        const towardCamera = new THREE.Vector3(0, 0, 1).applyQuaternion(this.rig.quaternion);
        this.cards = opening.cards.map((view) => new Card(this, view, n));
        const rises = this.cards.map((card, i) => {
            const start = mouth.clone().add(new THREE.Vector3(0, -CARD_H / 2, -0.05));
            const peak = mouth.clone().add(new THREE.Vector3(0, CARD_H * 0.9, 0.2));
            const stackPos = stackBase.clone().addScaledVector(towardCamera, (n - 1 - i) * 0.03);
            card.stackPos = stackPos;
            const q0 = this.facing(true);
            const q1 = q0.clone().multiply(new THREE.Quaternion().setFromAxisAngle(new THREE.Vector3(0, 0, 1), rand(-0.05, 0.05)));
            card.root.position.copy(start);
            card.root.quaternion.copy(q0);
            card.root.visible = false;
            return this.tweens.wait(i * 0.09).then(() => {
                card.root.visible = true;
                sfx.whoosh(0.4);
                return this.tweens.to(0.55, (k) => {
                    const a = Math.min(1, k * 1.8);
                    const b = Math.max(0, (k - 0.45) / 0.55);
                    const pos = start.clone().lerp(peak, ease.out(a)).lerp(stackPos, ease.inOut(b));
                    card.root.position.copy(pos);
                    card.root.quaternion.slerpQuaternions(q0, q1, k);
                }, ease.linear);
            });
        });

        // The empty wrapper drops away.
        const packFrom = pack.root.position.clone();
        this.tweens.to(0.8, (k) => {
            pack.root.position.copy(packFrom).add(new THREE.Vector3(0, -k * 9, -k * 2));
            pack.root.rotation.z = k * 0.4;
            leak.material.opacity = 1 - k;
            this.revealLight.intensity *= 0.94;
        }, ease.in).then(() => {
            pack.dispose();
            if (this.pack === pack) this.pack = null;
            leak.removeFromParent();
            leak.material.dispose();
        });

        await Promise.all(rises);
        this.setPhase('reveal');
    }

    // ----- reveal --------------------------------------------------------------------------

    topOfStack() {
        return this.cards.find((c) => c.state === 'stack') ?? null;
    }

    /** Reveals the next card in slot order. Resolves false when there is none. */
    async revealTop(fast = false) {
        const card = this.topOfStack();
        if (!card || this.busy) return !!card;
        this.busy = true;
        this.skip = false;
        try {
            await this.reveal(card, fast);
            if (!this.topOfStack()) await this.showGrid();
        } finally {
            this.busy = false;
        }
        if (!this.topOfStack()) this.setPhase('done');
        return true;
    }

    async reveal(card, fast) {
        const rank = card.face.rank;
        card.state = 'showing';
        sfx.unlock();
        const showPos = this.anchor(0, 0.35, -6.4);
        const back = this.facing(true);
        const front = this.facing(false);
        const from = card.root.position.clone();
        const fromQ = card.root.quaternion.clone();

        await this.tweens.to(fast ? 0.2 : 0.32, (k) => {
            card.root.position.lerpVectors(from, showPos, k);
            card.root.quaternion.slerpQuaternions(fromQ, back, k);
        }, ease.out);

        // The build-up, scaled by rarity.
        const rays = rank >= 3 ? this.addRays(showPos, rank) : null;
        if (rank >= 2) {
            const seconds = fast ? 0.45 : [0, 0, 0.8, 1.3, 2.0][rank];
            const stop = sfx.charge(rank, seconds);
            this.revealLight.color.set(RANK_COLOURS[rank]);
            this.revealLight.position.copy(showPos).addScaledVector(new THREE.Vector3(0, 0, 1).applyQuaternion(this.rig.quaternion), 1.5);
            if (rank >= 4) this.vignette(0.7, seconds);
            await this.tweens.to(seconds, (k) => {
                const amp = 0.015 + k * k * (0.04 + rank * 0.03);
                const wobble = rank >= 4 ? Math.sin(k * 18) * 0.35 * k : 0;
                card.root.position.copy(showPos).add(new THREE.Vector3(rand(-amp, amp), rand(-amp, amp), 0));
                card.root.quaternion.copy(back).multiply(new THREE.Quaternion().setFromAxisAngle(new THREE.Vector3(0, 1, 0), wobble));
                card.setGlow(rank, 1.5 + k * (2 + rank));
                this.revealLight.intensity = k * (25 + rank * 20);
                if (rays) { rays.material.opacity = k * 0.8; rays.scale.setScalar(4 + k * 4); }
                if (Math.random() < 0.3 + k) this.sparks.emit(card.root.position, 1, [RANK_COLOURS[rank]], { speed: 1.2, life: 0.6, size: 0.8, spread: 1.6 });
            }, ease.in);
            stop();
        }

        // The flip.
        sfx.flip();
        const lift = new THREE.Vector3(0, 0, 1).applyQuaternion(this.rig.quaternion);
        await this.tweens.to(fast ? 0.3 : 0.42, (k) => {
            card.root.quaternion.slerpQuaternions(back, front, k);
            card.root.position.copy(showPos).addScaledVector(lift, Math.sin(k * Math.PI) * 0.8);
        }, ease.inOut);
        card.faceUp = true;

        // The payoff.
        if (rank >= 2) {
            const colours = rank >= 4 ? ['#ff4040', '#ffc94a', '#5cff8a', '#4dd2ff', '#ff5ad1', '#ffffff'] : [RANK_COLOURS[rank], '#ffffff'];
            this.sparks.emit(card.root.position, [0, 0, 120, 280, 500][rank], colours, { speed: 5 + rank * 2, life: 1.2, size: 1.6, spread: 1 });
            this.pulseBloom(rank >= 4 ? 2.6 : rank >= 3 ? 1.8 : 1.1);
        }
        if (rank >= 3) {
            this.shockwave(card.root.position, RANK_COLOURS[rank]);
            if (rank >= 4) this.tweens.wait(0.15).then(() => this.shockwave(card.root.position, '#ffffff'));
            this.flash(rank >= 4 ? 0.85 : 0.45);
            this.shake = rank >= 4 ? 0.5 : 0.25;
        }
        sfx.chime(rank);
        this.labels(card);
        this.dotnet.invokeMethodAsync('OnCardRevealed', card.view.index).catch(() => { });

        // Hold so it can be admired; a click skips.
        const hold = fast ? 0.3 : [0.45, 0.6, 1.1, 1.6, 2.2][rank];
        await this.tweens.to(hold, (k) => {
            card.setGlow(rank, rank >= 2 ? (2 + rank) * (1 - k * 0.6) : 0);
            return this.skip && k > 0.15;
        }, ease.linear);
        if (rays) this.tweens.to(0.4, (k) => { rays.material.opacity = 0.8 * (1 - k); }).then(() => { rays.removeFromParent(); rays.material.dispose(); });
        this.vignette(0, 0.4);
        this.tweens.to(0.5, (k) => { this.revealLight.intensity *= 1 - k * 0.3; });

        await this.tuck(card);
    }

    /** A revealed card shrinks away; nothing is shown again until the whole pack is. */
    async tuck(card) {
        const from = card.root.position.clone();
        const to = this.anchor(0, -2.5, -10);
        sfx.whoosh(0.4);
        await this.tweens.to(0.35, (k) => {
            card.root.position.lerpVectors(from, to, k);
            card.root.scale.setScalar(1 - k * 0.95);
        }, ease.in);
        this.revealLight.intensity = 0;
        card.setGlow(0, 0);
        card.root.visible = false;
        card.state = 'hidden';
    }

    /** The whole pack at once, face up in a grid facing the home view, in slot order. */
    async showGrid() {
        const n = this.cards.length;
        const cols = Math.min(n, Math.ceil(Math.sqrt(n * 1.8)));
        const rows = Math.ceil(n / cols);
        const stepX = CARD_W + GRID_GAP;
        const stepY = CARD_H + GRID_GAP;
        const right = new THREE.Vector3(1, 0, 0).applyQuaternion(this.rig.quaternion);
        const up = new THREE.Vector3(0, 1, 0).applyQuaternion(this.rig.quaternion);
        const facing = this.facing();
        const centre = this.lookTarget.clone();

        // Pull back until the grid fits, with a margin for the sidebar and hint.
        const halfV = THREE.MathUtils.degToRad(this.camera.fov / 2);
        const fitW = (cols * stepX) / 2 / (Math.tan(halfV) * this.camera.aspect);
        const fitH = (rows * stepY) / 2 / Math.tan(halfV);
        const dist = clamp(Math.max(fitW, fitH) * 1.15, this.homeDist, ORBIT_MAX_DIST);
        const fromDist = this.orbit.dist;
        this.tweens.to(0.8, (k) => { this.orbit.dist = fromDist + (dist - fromDist) * k; this.applyOrbit(); }, ease.inOut);

        const source = this.anchor(0, -2.5, -10);
        sfx.whoosh(0.7);
        const order = [...this.cards].sort((a, b) => a.view.index - b.view.index);
        await Promise.all(order.map((card, i) => {
            const row = Math.floor(i / cols);
            const inRow = row === rows - 1 ? n - row * cols : cols;
            const col = i - row * cols;
            const pos = centre.clone()
                .addScaledVector(right, (col - (inRow - 1) / 2) * stepX)
                .addScaledVector(up, ((rows - 1) / 2 - row) * stepY);
            card.gridPos = pos;
            card.root.position.copy(source);
            card.root.quaternion.copy(facing);
            card.root.scale.setScalar(0.05);
            return this.tweens.wait(i * 0.05).then(() => {
                card.root.visible = true;
                return this.tweens.to(0.55, (k) => {
                    card.root.position.lerpVectors(source, pos, k);
                    card.root.scale.setScalar(0.05 + 0.95 * k);
                }, ease.back);
            }).then(() => {
                card.state = 'grid';
                if (card.face.rank >= 2) this.sparks.emit(pos, 20 + card.face.rank * 15, [RANK_COLOURS[card.face.rank], '#ffffff'], { speed: 2.5, life: 0.7, size: 1, spread: 1.2 });
            });
        }));
        sfx.land(0.6);
    }

    labels(card) {
        const v = card.view;
        const lines = [];
        if (v.isNew) lines.push(['NEW!', '#7dffb0']);
        if (v.upgradeSource === 'Pity') lines.push(['GUARANTEED', RANK_COLOURS[card.face.rank]]);
        else if (v.upgradeTier > 0) lines.push([v.upgradeTier > 1 ? `UPGRADED ×${v.upgradeTier}` : 'UPGRADED', RANK_COLOURS[card.face.rank]]);
        lines.forEach(([text, colour], i) => {
            const sprite = textSprite(text, colour, { size: 0.5 });
            const start = card.root.position.clone().add(new THREE.Vector3(0, CARD_H / 2 + 0.4 + i * 0.6, 0.3).applyQuaternion(this.rig.quaternion));
            sprite.position.copy(start);
            this.scene.add(sprite);
            this.tweens.to(1.6, (k) => {
                sprite.position.copy(start).add(new THREE.Vector3(0, k * 0.8, 0));
                sprite.material.opacity = k < 0.15 ? k / 0.15 : 1 - Math.max(0, (k - 0.6) / 0.4);
                sprite.scale.set(2 * (1 + ease.elastic(Math.min(1, k * 3)) * 0.1), 0.5, 1);
            }, ease.linear).then(() => { sprite.removeFromParent(); sprite.material.map.dispose(); sprite.material.dispose(); });
        });
    }

    async sweep(card, i) {
        card.state = 'gone';
        const from = card.root.position.clone();
        const dir = new THREE.Vector3(i % 2 ? 1 : -1, 0.6, -0.4).normalize();
        const spin = rand(-3, 3);
        await this.tweens.to(0.45 + i * 0.04, (k) => {
            card.root.position.copy(from).addScaledVector(dir, k * k * 22);
            card.root.rotateZ(spin * 0.02);
        }, ease.in);
        card.dispose();
    }

    // ----- effects -------------------------------------------------------------------------

    addRays(pos, rank) {
        const mat = new THREE.MeshBasicMaterial({
            map: raysTexture(), color: new THREE.Color(RANK_COLOURS[rank]).multiplyScalar(2),
            transparent: true, opacity: 0, blending: THREE.AdditiveBlending, depthWrite: false,
        });
        const rays = new THREE.Mesh(new THREE.PlaneGeometry(1, 1), mat);
        rays.position.copy(pos).addScaledVector(new THREE.Vector3(0, 0, -1).applyQuaternion(this.rig.quaternion), 0.6);
        rays.quaternion.copy(this.rig.quaternion);
        rays.userData.spin = rank >= 4 ? 0.9 : 0.4;
        this.scene.add(rays);
        this.effects.push(rays);
        return rays;
    }

    shockwave(pos, colour) {
        const ring = new THREE.Mesh(new THREE.RingGeometry(0.85, 1, 64), new THREE.MeshBasicMaterial({
            color: new THREE.Color(colour).multiplyScalar(3), transparent: true, blending: THREE.AdditiveBlending, depthWrite: false, side: THREE.DoubleSide,
        }));
        ring.position.copy(pos);
        ring.quaternion.copy(this.rig.quaternion);
        this.scene.add(ring);
        this.tweens.to(0.8, (k) => {
            ring.scale.setScalar(0.5 + k * 9);
            ring.material.opacity = 1 - k;
        }, ease.out).then(() => { ring.removeFromParent(); ring.geometry.dispose(); ring.material.dispose(); });
    }

    flash(strength) {
        this.flashEl?.animate([{ opacity: strength }, { opacity: 0 }], { duration: 600, easing: 'ease-out' });
    }

    vignette(opacity, seconds) {
        if (!this.vignetteEl) return;
        this.vignetteEl.animate([{ opacity: getComputedStyle(this.vignetteEl).opacity }, { opacity }],
            { duration: seconds * 1000, easing: 'ease-in-out', fill: 'forwards' });
    }

    pulseBloom(peak) {
        this.tweens.to(1.2, (k) => { this.bloom.strength = this.bloomBase + (peak - this.bloomBase) * (1 - k); }, ease.out);
    }

    // ----- input ---------------------------------------------------------------------------

    setPointer(e) {
        const rect = this.renderer.domElement.getBoundingClientRect();
        this.pointerPx = { x: e.clientX, y: e.clientY };
        this.pointer.set(((e.clientX - rect.left) / rect.width) * 2 - 1, -((e.clientY - rect.top) / rect.height) * 2 + 1);
        this.raycaster.setFromCamera(this.pointer, this.camera);
    }

    hitCard(states) {
        const meshes = [];
        for (const c of this.cards) if (states.includes(c.state)) meshes.push(c.hitbox);
        const hit = this.raycaster.intersectObjects(meshes, false)[0];
        return hit ? hit.object.userData.card : null;
    }

    pointerDown(e) {
        sfx.unlock();
        this.setPointer(e);
        this.renderer.domElement.setPointerCapture?.(e.pointerId);

        if (this.inspected) {
            const hit = this.hitCard(['inspect']);
            if (hit) this.drag = { kind: 'rotate', x: e.clientX, y: e.clientY, moved: 0 };
            else this.endInspect();
            return;
        }

        if (this.phase === 'pack' && this.pack) {
            const hit = this.raycaster.intersectObjects(this.pack.hitboxes, false)[0];
            if (hit) {
                const local = this.pack.root.worldToLocal(hit.point.clone());
                if (local.y > PACK_H / 2 - PACK_LID - 0.45) {
                    this.pack.tearing = true;
                    if (this.pack.progress === 0) this.pack.beginTear(local.x, local.x < 0 ? 1 : -1);
                    this.drag = { kind: 'tear', lastRip: this.pack.progress };
                } else {
                    this.drag = { kind: 'spin', x: e.clientX, y: e.clientY };
                }
                return;
            }
        }

        if (this.phase === 'reveal' && !this.busy) {
            const hit = this.hitCard(['stack']);
            if (hit) { this.revealTop(); return; }
        }
        if (this.busy) this.skip = true;

        // In the grid: click a card to inspect it, drag a card to move it, drag empty space to orbit.
        if (this.canOrbit()) {
            const card = this.hitCard(['grid']);
            this.drag = { kind: card ? 'card-pending' : 'orbit-pending', card, x: e.clientX, y: e.clientY };
        }
    }

    pointerMove(e) {
        this.setPointer(e);
        const d = this.drag;
        if (!d) { this.hover(); return; }

        if (d.kind === 'tear' && this.pack) {
            const plane = new THREE.Plane().setFromNormalAndCoplanarPoint(
                new THREE.Vector3(0, 0, 1).applyQuaternion(this.pack.root.quaternion), this.pack.root.position);
            const p = new THREE.Vector3();
            if (this.raycaster.ray.intersectPlane(plane, p)) {
                const local = this.pack.root.worldToLocal(p);
                const along = (local.x - this.pack.tearStart) * this.pack.tearDir;
                const progress = clamp(along / Math.max(0.8, this.pack.tearFar * 0.92), 0, 1);
                if (progress > this.pack.progress) {
                    this.setTear(progress);
                    if (progress - d.lastRip > 0.05) { sfx.rip(); d.lastRip = progress; this.tearSparks(); }
                    if (progress >= 1) { this.drag = null; this.completeTear(); }
                }
            }
        } else if (d.kind === 'spin' && this.pack) {
            this.pack.spinVel += (e.clientX - d.x) * 0.012;
            this.pack.tiltVel += (e.clientY - d.y) * 0.006;
            d.x = e.clientX; d.y = e.clientY;
        } else if (d.kind === 'card-pending') {
            if (Math.hypot(e.clientX - d.x, e.clientY - d.y) > 6) this.beginMove(d.card);
        } else if (d.kind === 'move') {
            const p = new THREE.Vector3();
            if (this.raycaster.ray.intersectPlane(d.plane, p)) d.target.copy(p).sub(d.grab);
        } else if (d.kind === 'orbit-pending') {
            if (Math.hypot(e.clientX - d.x, e.clientY - d.y) > 6) this.drag = { kind: 'orbit', x: e.clientX, y: e.clientY };
        } else if (d.kind === 'orbit') {
            if (!this.canOrbit()) { this.drag = null; return; }
            this.orbit.yaw -= (e.clientX - d.x) * 0.006;
            this.orbit.pitch = clamp(this.orbit.pitch + (e.clientY - d.y) * 0.005, -ORBIT_PITCH_LIMIT, ORBIT_PITCH_LIMIT);
            d.x = e.clientX; d.y = e.clientY;
        } else if (d.kind === 'rotate' && this.inspected) {
            const dx = e.clientX - d.x, dy = e.clientY - d.y;
            d.moved += Math.abs(dx) + Math.abs(dy);
            this.inspected.spinVel.x += dy * 0.004;
            this.inspected.spinVel.y += dx * 0.004;
            d.x = e.clientX; d.y = e.clientY;
        }
    }

    pointerUp() {
        const d = this.drag;
        this.drag = null;
        if (!d) return;
        if (d.kind === 'card-pending') this.beginInspect(d.card);
        else if (d.kind === 'move') this.endMove(d);
    }

    hover() {
        let cursor = 'default';
        if (this.inspected) cursor = this.hitCard(['inspect']) ? 'grab' : 'zoom-out';
        else if (this.phase === 'pack' && this.pack) {
            const hit = this.raycaster.intersectObjects(this.pack.hitboxes, false)[0];
            if (hit) {
                const local = this.pack.root.worldToLocal(hit.point.clone());
                cursor = local.y > PACK_H / 2 - PACK_LID - 0.45 ? 'col-resize' : 'grab';
            }
        } else if (this.phase === 'reveal' && this.hitCard(['stack'])) cursor = 'pointer';
        else if (this.canOrbit()) cursor = this.drag?.kind === 'orbit' || this.drag?.kind === 'move' ? 'grabbing' : 'grab';
        this.renderer.domElement.style.cursor = cursor;
        this.hovered = this.hitCard(['grid', 'stack']);
    }

    /**
     * Picks a grid card up. It slides in a plane facing the camera through where it lay, keeping
     * the point that was grabbed under the pointer, and is held a little toward the camera.
     */
    beginMove(card) {
        const normal = new THREE.Vector3();
        this.camera.getWorldDirection(normal).negate();
        const plane = new THREE.Plane().setFromNormalAndCoplanarPoint(normal, card.gridPos);
        const hit = new THREE.Vector3();
        if (!this.raycaster.ray.intersectPlane(plane, hit)) hit.copy(card.gridPos);
        card.state = 'held';
        card.restQ = card.root.quaternion.clone();
        this.drag = {
            kind: 'move', card, plane, normal,
            grab: hit.clone().sub(card.gridPos),
            target: card.gridPos.clone(),
            vel: new THREE.Vector3(),
        };
        sfx.whoosh(0.35);
    }

    endMove(d) {
        const card = d.card;
        card.gridPos = d.target.clone();
        card.state = 'settling';
        const from = card.root.position.clone();
        const fromQ = card.root.quaternion.clone();
        this.tweens.to(0.3, (k) => {
            card.root.position.lerpVectors(from, card.gridPos, k);
            card.root.quaternion.slerpQuaternions(fromQ, card.restQ, k);
        }, ease.out).then(() => {
            if (card.state === 'settling') card.state = 'grid';
            sfx.land(0.4);
        });
    }

    /** A held card trails the pointer slightly and leans in the direction it is moving. */
    updateHeld(card, d, dt) {
        const p = card.root.position;
        const before = p.clone();
        const goal = d.target.clone().addScaledVector(d.normal, 0.8);
        p.x = damp(p.x, goal.x, 18, dt);
        p.y = damp(p.y, goal.y, 18, dt);
        p.z = damp(p.z, goal.z, 18, dt);
        d.vel.lerp(p.clone().sub(before).divideScalar(Math.max(dt, 1e-4)), 0.3);
        const axis = new THREE.Vector3().crossVectors(d.normal, d.vel);
        const angle = Math.min(axis.length() * 0.03, 0.6);
        const tilt = angle > 1e-4 ? new THREE.Quaternion().setFromAxisAngle(axis.normalize(), angle) : new THREE.Quaternion();
        card.root.quaternion.slerp(tilt.multiply(card.restQ), 1 - Math.exp(-12 * dt));
    }

    beginInspect(card) {
        if (this.inspected) return;
        card.state = 'inspect';
        card.restore = { pos: card.root.position.clone(), quat: card.root.quaternion.clone() };
        card.spin = new THREE.Quaternion();
        card.spinVel = new THREE.Vector2();
        card.inspectK = 0;
        this.inspected = card;
        this.vignette(0.55, 0.35);
        sfx.whoosh(0.5);
        const from = card.root.position.clone();
        const fromQ = card.root.quaternion.clone();
        const faceDown = new THREE.Vector3(0, 0, 1).applyQuaternion(fromQ).y < 0;
        if (faceDown) card.spin.copy(FLIP_Y);
        card.inspectFrom = { from, fromQ };
        this.tweens.to(0.45, (k) => { card.inspectK = k; }, ease.out);
    }

    endInspect(immediate = false) {
        const card = this.inspected;
        if (!card) return;
        this.inspected = null;
        this.vignette(0, 0.3);
        if (immediate) { card.state = 'grid'; return; }
        card.state = 'returning';
        const from = card.root.position.clone();
        const fromQ = card.root.quaternion.clone();
        const to = card.restore.pos;
        sfx.whoosh(0.4);
        this.tweens.to(0.45, (k) => {
            card.root.position.lerpVectors(from, to, k);
            card.root.position.y += Math.sin(k * Math.PI) * 0.8;
            card.root.quaternion.slerpQuaternions(fromQ, card.restore.quat, k);
        }, ease.inOut).then(() => {
            sfx.land(0.5);
            if (card.state === 'returning') card.state = 'grid';
        });
    }

    // ----- frame ---------------------------------------------------------------------------

    frame() {
        this.raf = requestAnimationFrame(this.frame);
        const dt = Math.min(this.clock.getDelta(), 1 / 30);
        this.time += dt;
        const t = this.time;

        this.tweens.update(dt);
        this.updatePack(dt, t);
        this.updateDebris(dt);
        this.sparks.update(dt);
        for (const fx of this.effects) if (fx.parent) fx.rotation.z += (fx.userData.spin ?? 0) * dt;
        this.effects = this.effects.filter((fx) => fx.parent);

        for (const card of this.cards) {
            if (card.state === 'inspect') this.updateInspect(card, dt, t);
            else if (card.state === 'held' && this.drag?.card === card) this.updateHeld(card, this.drag, dt);
            const hovered = this.hovered === card && (card.state === 'grid'
                ? !this.drag && !this.inspected
                : card.state === 'stack' && this.phase === 'reveal' && !this.busy);
            card.update(dt, t, hovered);
        }
        if (this.canOrbit()) this.applyOrbit();

        // Camera: sway toward the pointer, plus any shake.
        this.shake = Math.max(0, this.shake - dt * 0.9);
        const right = new THREE.Vector3().setFromMatrixColumn(this.rig.matrixWorld, 0);
        const up = new THREE.Vector3().setFromMatrixColumn(this.rig.matrixWorld, 1);
        // No sway while orbiting: the drag already moves the camera.
        const sway = this.canOrbit() ? 0 : 1;
        this.swayX = damp(this.swayX ?? 0, this.pointer.x * sway, 3, dt);
        this.swayY = damp(this.swayY ?? 0, this.pointer.y * sway, 3, dt);
        const s = this.shake * this.shake;
        this.camera.position.copy(this.rig.position)
            .addScaledVector(right, this.swayX * 0.45 + rand(-s, s))
            .addScaledVector(up, this.swayY * 0.25 + rand(-s, s));
        this.camera.lookAt(this.lookTarget);

        if (this.backdrop) for (const tick of this.backdrop.ticks) tick(t, dt);

        for (const card of this.cards) card.renderArt(this.renderer, this.camera, dt);
        this.renderer.setRenderTarget(null);
        this.composer.render(dt);
    }

    updatePack(dt, t) {
        const pack = this.pack;
        if (!pack || !pack.home) return;
        pack.time += dt;
        if (this.phase === 'pack' || this.phase === 'loading') {
            // Spring back to face the camera; a flick spins it.
            pack.spinVel += -pack.spin * 10 * dt;
            pack.spinVel *= Math.exp(-2.2 * dt);
            pack.spin += pack.spinVel * dt;
            pack.tiltVel += -pack.tilt * 12 * dt;
            pack.tiltVel *= Math.exp(-3 * dt);
            pack.tilt += pack.tiltVel * dt;
            const hoverX = this.drag ? 0 : this.pointer.x * 0.25;
            const hoverY = this.drag ? 0 : -this.pointer.y * 0.15;
            pack.root.quaternion.copy(this.facing()).multiply(new THREE.Quaternion().setFromEuler(
                new THREE.Euler(pack.tilt + hoverY + Math.sin(t * 1.3) * 0.03, pack.spin + hoverX, Math.sin(t * 0.9) * 0.03)));
            if (this.phase === 'pack') {
                pack.root.position.copy(pack.home).add(new THREE.Vector3(0, Math.sin(t * 1.6) * 0.12, 0));
            }
            pack.tearGlow.material.opacity = 0.6 + Math.sin(t * 12) * 0.3;
        }
    }

    updateDebris(dt) {
        this.debris = this.debris.filter((d) => {
            d.life -= dt;
            d.vel.y -= 20 * dt;
            d.obj.position.addScaledVector(d.vel, dt);
            d.obj.rotation.x += d.spin.x * dt;
            d.obj.rotation.y += d.spin.y * dt;
            d.obj.rotation.z += d.spin.z * dt;
            if (d.life <= 0) { disposeTree(d.obj); d.obj.removeFromParent(); return false; }
            return true;
        });
    }

    updateInspect(card, dt, t) {
        const k = card.inspectK;
        const pos = this.anchor(0, 0, -6.4);
        card.spinVel.multiplyScalar(Math.exp(-4 * dt));
        const up = new THREE.Vector3(0, 1, 0).applyQuaternion(this.rig.quaternion);
        // The spin lives in the camera's frame, so dragging right always turns the card right.
        card.spin.premultiply(new THREE.Quaternion().setFromAxisAngle(new THREE.Vector3(0, 1, 0), card.spinVel.y))
            .premultiply(new THREE.Quaternion().setFromAxisAngle(new THREE.Vector3(1, 0, 0), card.spinVel.x));
        const hover = this.drag ? new THREE.Quaternion() : new THREE.Quaternion().setFromEuler(
            new THREE.Euler(-this.pointer.y * 0.35, this.pointer.x * 0.45, 0));
        const target = this.rig.quaternion.clone().multiply(hover).multiply(card.spin);
        const bob = Math.sin(t * 1.5) * 0.05;
        card.root.position.lerpVectors(card.inspectFrom.from, pos.clone().add(up.clone().multiplyScalar(bob)), k);
        card.root.quaternion.slerpQuaternions(card.inspectFrom.fromQ, target, k);
    }
}

// ---------------------------------------------------------------------------------------------

// A foil pack is a pillow, not a slab: full-bodied in the middle where the cards sit, pressed
// flat into the crimped seals at the ends, and rounded off at the side seams.
const PACK_DEPTH = 0.46;   // thickest point, at the middle
const PACK_PINCH = 0.95;   // distance over which an end flattens into its seal
const PACK_SEAM = 0.4;     // distance over which a side rounds into its seam

function smooth(t) {
    const x = clamp(t, 0, 1);
    return x * x * (3 - 2 * x);
}

/** Half-thickness of the pack at pack-local (x, y). */
function packHalfDepth(x, y) {
    const end = 0.08 + 0.92 * Math.sqrt(smooth((PACK_H / 2 - Math.abs(y)) / PACK_PINCH));
    const seam = 0.35 + 0.65 * Math.sqrt(smooth((PACK_W / 2 - Math.abs(x)) / PACK_SEAM));
    return (PACK_DEPTH / 2) * end * seam;
}

/** A box of the pack's footprint whose faces are pushed out to the pillow profile. */
function pillowGeometry(height, centreY, scale = 1) {
    const geo = new THREE.BoxGeometry(PACK_W, height, 1, 28, Math.max(4, Math.round(height * 10)), 2);
    const pos = geo.attributes.position;
    for (let i = 0; i < pos.count; i++) {
        const x = pos.getX(i);
        const y = pos.getY(i);
        pos.setZ(i, pos.getZ(i) * 2 * packHalfDepth(x, y + centreY) * scale);
    }
    geo.computeVertexNormals();
    return geo;
}

class Pack {
    constructor(stage, view) {
        this.stage = stage;
        this.view = view;
        this.progress = 0;
        this.spin = 0; this.spinVel = 0; this.tilt = 0; this.tiltVel = 0;
        this.time = 0;
        const p = palette(view.setId);

        const front = canvasTexture(drawPackFront(view));
        const back = canvasTexture(drawPackBack(view));
        const crop = (tex, from, to) => {
            const t = tex.clone();
            t.repeat.set(1, to - from);
            t.offset.set(0, from);
            t.needsUpdate = true;
            return t;
        };
        const split = (PACK_H - PACK_LID) / PACK_H;
        const face = (map) => new THREE.MeshPhysicalMaterial({ map, metalness: 0.55, roughness: 0.3, clearcoat: 1, clearcoatRoughness: 0.12 });
        const side = new THREE.MeshStandardMaterial({ color: p.accent, metalness: 0.9, roughness: 0.3 });
        this.root = new THREE.Group();
        stage.scene.add(this.root);
        const lowerH = PACK_H - PACK_LID;
        const lower = new THREE.Mesh(pillowGeometry(lowerH, -PACK_LID / 2),
            [side, side, side, side, face(crop(front, 0, split)), face(crop(back, 0, split))]);
        lower.position.y = -PACK_LID / 2;
        lower.castShadow = true;
        this.root.add(lower);

        this.lidY = PACK_H / 2 - PACK_LID / 2;
        this.lid = new THREE.Group();
        this.lid.position.y = this.lidY;
        this.root.add(this.lid);
        const lidMesh = new THREE.Mesh(pillowGeometry(PACK_LID, this.lidY, 0.97),
            [side, side, side, side, face(crop(front, split, 1)), face(crop(back, split, 1))]);
        lidMesh.castShadow = true;
        this.lid.add(lidMesh);

        // Crimped seals at both ends.
        const crimpShape = new THREE.Shape();
        const teeth = 22;
        crimpShape.moveTo(-PACK_W / 2, 0);
        for (let i = 0; i <= teeth; i++) {
            const x = -PACK_W / 2 + (i / teeth) * PACK_W;
            crimpShape.lineTo(x, i % 2 ? 0.26 : 0.18);
        }
        crimpShape.lineTo(PACK_W / 2, 0);
        crimpShape.closePath();
        const crimpGeo = new THREE.ExtrudeGeometry(crimpShape, { depth: 0.05, bevelEnabled: false }).translate(0, 0, -0.025);
        const silver = new THREE.MeshStandardMaterial({ color: '#d8d8e0', metalness: 1, roughness: 0.25 });
        const topCrimp = new THREE.Mesh(crimpGeo, silver);
        topCrimp.position.y = PACK_LID / 2 - 0.02;
        this.lid.add(topCrimp);
        const bottomCrimp = new THREE.Mesh(crimpGeo, silver);
        bottomCrimp.rotation.z = Math.PI;
        bottomCrimp.position.y = -PACK_H / 2 + 0.02;
        this.root.add(bottomCrimp);

        // The glowing tear.
        const glowGeo = new THREE.PlaneGeometry(PACK_W, 0.07).translate(PACK_W / 2, 0, 0);
        this.tearGlow = new THREE.Mesh(glowGeo, new THREE.MeshBasicMaterial({
            color: new THREE.Color(p.glow).multiplyScalar(4), transparent: true, blending: THREE.AdditiveBlending, depthWrite: false,
        }));
        this.tearGlow.position.set(-PACK_W / 2, PACK_H / 2 - PACK_LID, packHalfDepth(0, PACK_H / 2 - PACK_LID) + 0.01);
        this.tearGlow.scale.x = 0.001;
        this.root.add(this.tearGlow);
        this.hitboxes = [lower, lidMesh];
        this.beginTear(-PACK_W / 2, 1);
    }

    /** A tear runs from where the finger went down to the far edge. */
    beginTear(x, dir) {
        this.tearStart = clamp(x, -PACK_W / 2, PACK_W / 2);
        this.tearDir = dir;
        this.tearFar = dir > 0 ? PACK_W / 2 - this.tearStart : this.tearStart + PACK_W / 2;
    }

    dispose() {
        disposeTree(this.root);
        this.root.removeFromParent();
    }
}

// ---------------------------------------------------------------------------------------------

class Card {
    constructor(stage, view, count) {
        this.stage = stage;
        this.view = view;
        this.face = view.face;
        this.state = 'stack';
        this.faceUp = false;
        this.count = count;
        const full = isFullArt(this.face);
        const win = full ? FULL_ART_WINDOW : ART_WINDOW;
        const lift = CARD_T / 2;

        this.root = new THREE.Group();
        stage.scene.add(this.root);

        const frameTex = canvasTexture(full ? drawFullArtBase(this.face) : drawCardFace(this.face));
        const front = new THREE.Mesh(stage.geo.face, new THREE.MeshStandardMaterial({ map: frameTex, roughness: 0.75, metalness: 0, envMapIntensity: 0.4 }));
        front.position.z = lift + 0.001;
        front.castShadow = true;
        this.root.add(front);

        const pxW = full ? 512 : 640;
        const pxH = Math.round(pxW / win.aspect);
        this.rt = new THREE.WebGLRenderTarget(pxW, pxH, { type: THREE.HalfFloatType, samples: 4 });
        const art = new THREE.Mesh(full ? stage.geo.fullArt : stage.geo.art, new THREE.MeshBasicMaterial({
            map: this.rt.texture, polygonOffset: true, polygonOffsetFactor: -1, polygonOffsetUnits: -1,
        }));
        art.position.set(win.x, win.y, lift + 0.002);
        this.root.add(art);
        this.art = createArt(this.face, win.aspect);
        stage.renderer.compileAsync?.(this.art.scene, this.art.camera).catch(() => { });

        if (full) {
            const overlay = new THREE.Mesh(stage.geo.face, new THREE.MeshBasicMaterial({
                map: canvasTexture(drawFullArtOverlay(this.face)), transparent: true,
                polygonOffset: true, polygonOffsetFactor: -2, polygonOffsetUnits: -2,
            }));
            overlay.position.z = lift + 0.003;
            this.root.add(overlay);
        }

        const foilStrength = this.face.variant === 'foil' ? 0.35 : full ? 0.35 : this.face.rank >= 3 ? 0.12 : 0;
        if (foilStrength > 0) {
            this.foil = new THREE.Mesh(stage.geo.face, foilMaterial(foilStrength, full));
            this.foil.material.polygonOffset = true;
            this.foil.material.polygonOffsetFactor = -3;
            this.foil.material.polygonOffsetUnits = -3;
            this.foil.position.z = lift + 0.004;
            this.root.add(this.foil);
        }

        const back = new THREE.Mesh(stage.geo.face, stage.backMaterial);
        back.rotation.y = Math.PI;
        back.position.z = -lift - 0.001;
        back.castShadow = true;
        this.root.add(back);

        const edgeColour = this.face.rank >= 2 ? '#b8923a' : '#16141a';
        const edge = new THREE.Mesh(stage.geo.edge, new THREE.MeshStandardMaterial({ color: edgeColour, metalness: this.face.rank >= 2 ? 0.9 : 0.2, roughness: 0.35 }));
        edge.castShadow = true;
        this.root.add(edge);

        this.hitbox = new THREE.Mesh(new THREE.BoxGeometry(CARD_W, CARD_H, 0.08), new THREE.MeshBasicMaterial({ visible: false }));
        this.hitbox.userData.card = this;
        this.root.add(this.hitbox);

        this.glow = new THREE.Sprite(new THREE.SpriteMaterial({
            map: softDotTexture(), color: new THREE.Color(RANK_COLOURS[this.face.rank]),
            transparent: true, opacity: 0, depthWrite: false, blending: THREE.AdditiveBlending,
        }));
        this.glow.scale.set(5, 6.5, 1);
        this.glow.renderOrder = -1;
        this.root.add(this.glow);
        this.glowLevel = 0;

        this.hoverLift = 0;
        this.local = new THREE.Vector3();
    }

    setGlow(rank, level) {
        this.glowLevel = level;
        this.glow.material.color.set(RANK_COLOURS[rank]).multiplyScalar(Math.max(1, level * 0.6));
    }

    update(dt, t, hovered) {
        // The tease: the top card of the stack glows faintly if it is rare or better.
        if (this.state === 'stack') {
            const isTop = this.stage.topOfStack() === this;
            const tease = isTop && this.face.rank >= 2 ? 0.8 + Math.sin(t * (3 + this.face.rank)) * 0.4 : 0;
            this.setGlow(this.face.rank, tease);
            this.hoverLift = damp(this.hoverLift, hovered ? 1 : 0, 12, dt);
            if (this.stackPos && this.stage.phase === 'reveal') {
                const toward = new THREE.Vector3(0, 0, 1).applyQuaternion(this.stage.rig.quaternion);
                this.root.position.copy(this.stackPos).addScaledVector(toward, this.hoverLift * 0.6)
                    .add(new THREE.Vector3(0, this.hoverLift * 0.25, 0));
            }
        } else if (this.state === 'grid' && this.gridPos) {
            // A card under the pointer leans out of the grid toward the camera.
            this.hoverLift = damp(this.hoverLift, hovered ? 1 : 0, 12, dt);
            const toward = this.stage.camera.position.clone().sub(this.gridPos).normalize();
            this.root.position.copy(this.gridPos).addScaledVector(toward, this.hoverLift * 0.5);
        }
        this.glow.material.opacity = damp(this.glow.material.opacity, this.glowLevel > 0 ? Math.min(1, this.glowLevel / 3) : 0, 8, dt);
        this.glow.visible = this.glow.material.opacity > 0.01;
        if (this.foil) this.foil.material.uniforms.uTime.value = t;
    }

    /** Renders the art scene into the card's texture, if the face can be seen. */
    renderArt(renderer, camera, dt) {
        if (this.state === 'stack' || !this.root.visible) return;
        this.local.copy(camera.position);
        this.root.worldToLocal(this.local);
        if (this.local.z <= 0.05) return;
        const px = clamp(this.local.x / this.local.z, -1.2, 1.2);
        const py = clamp(this.local.y / this.local.z, -1.2, 1.2);
        this.art.parallax(px, py);
        this.art.tick(dt);
        renderer.setRenderTarget(this.rt);
        renderer.render(this.art.scene, this.art.camera);
    }

    dispose() {
        this.art.dispose();
        this.rt.dispose();
        this.root.traverse((o) => {
            if (o.material && o.material !== this.stage.backMaterial) {
                if (o.material.map && !o.material.map.userData?.shared && o.material.map !== softDotTexture() && o.material.map !== this.rt.texture) o.material.map.dispose();
                o.material.dispose();
            }
        });
        this.hitbox.geometry.dispose();
        this.root.removeFromParent();
    }
}

// ---------------------------------------------------------------------------------------------

class Sparks {
    constructor(max) {
        this.max = max;
        this.pos = new Float32Array(max * 3);
        this.col = new Float32Array(max * 3);
        this.vel = new Float32Array(max * 3);
        this.life = new Float32Array(max);
        this.maxLife = new Float32Array(max);
        this.base = new Float32Array(max * 3);
        this.next = 0;
        const geo = new THREE.BufferGeometry();
        geo.setAttribute('position', new THREE.BufferAttribute(this.pos, 3));
        geo.setAttribute('color', new THREE.BufferAttribute(this.col, 3));
        this.points = new THREE.Points(geo, new THREE.PointsMaterial({
            size: 0.12, map: softDotTexture(), vertexColors: true, transparent: true,
            depthWrite: false, blending: THREE.AdditiveBlending,
        }));
        this.points.frustumCulled = false;
        this.geo = geo;
    }

    emit(origin, count, colours, { speed = 3, life = 1, size = 1, up = 1, spread = 1 } = {}) {
        const c = new THREE.Color();
        for (let n = 0; n < count; n++) {
            const i = this.next;
            this.next = (this.next + 1) % this.max;
            this.pos[i * 3] = origin.x + rand(-0.3, 0.3) * spread;
            this.pos[i * 3 + 1] = origin.y + rand(-0.3, 0.3) * spread;
            this.pos[i * 3 + 2] = origin.z + rand(-0.3, 0.3) * spread;
            const dir = new THREE.Vector3(rand(-1, 1), rand(-0.4, 1) * up, rand(-1, 1)).normalize().multiplyScalar(speed * rand(0.3, 1));
            this.vel[i * 3] = dir.x; this.vel[i * 3 + 1] = dir.y; this.vel[i * 3 + 2] = dir.z;
            this.life[i] = this.maxLife[i] = life * rand(0.6, 1.2);
            c.set(colours[n % colours.length]).multiplyScalar(2.2 * size);
            this.base[i * 3] = c.r; this.base[i * 3 + 1] = c.g; this.base[i * 3 + 2] = c.b;
        }
    }

    update(dt) {
        for (let i = 0; i < this.max; i++) {
            if (this.life[i] <= 0) { this.col[i * 3] = this.col[i * 3 + 1] = this.col[i * 3 + 2] = 0; continue; }
            this.life[i] -= dt;
            this.vel[i * 3 + 1] -= 6 * dt;
            for (let a = 0; a < 3; a++) {
                this.vel[i * 3 + a] *= 1 - 1.2 * dt;
                this.pos[i * 3 + a] += this.vel[i * 3 + a] * dt;
            }
            const k = Math.max(0, this.life[i] / this.maxLife[i]);
            this.col[i * 3] = this.base[i * 3] * k;
            this.col[i * 3 + 1] = this.base[i * 3 + 1] * k;
            this.col[i * 3 + 2] = this.base[i * 3 + 2] * k;
        }
        this.geo.attributes.position.needsUpdate = true;
        this.geo.attributes.color.needsUpdate = true;
    }
}

// ---------------------------------------------------------------------------------------------
// Collection thumbnails: each card's art rendered once, composed with its frame into an image.

let thumbRenderer = null;
const thumbCache = new Map();

export async function paintThumbnails(host, faces) {
    if (!host) return;
    const byId = new Map(faces.map((f) => [f.id, f]));
    const images = [...host.querySelectorAll('img[data-card]')];
    for (const img of images) {
        const id = img.dataset.card;
        if (thumbCache.has(id)) {
            if (img.src !== thumbCache.get(id)) img.src = thumbCache.get(id);
            continue;
        }
        const face = byId.get(id);
        if (!face) continue;
        thumbCache.set(id, renderThumbnail(face));
        img.src = thumbCache.get(id);
        await new Promise((r) => requestAnimationFrame(r));
    }
}

function renderThumbnail(face) {
    const full = isFullArt(face);
    const win = full ? FULL_ART_WINDOW : ART_WINDOW;
    const artW = full ? 296 : 272, artH = Math.round(artW / win.aspect);
    if (!thumbRenderer) {
        thumbRenderer = new THREE.WebGLRenderer({ antialias: true, preserveDrawingBuffer: true });
        thumbRenderer.toneMapping = THREE.ACESFilmicToneMapping;
        thumbRenderer.outputColorSpace = THREE.SRGBColorSpace;
    }
    thumbRenderer.setPixelRatio(1);
    thumbRenderer.setSize(artW, artH, false);
    const art = createArt(face, win.aspect);
    for (let i = 0; i < 40; i++) art.tick(0.05);
    thumbRenderer.render(art.scene, art.camera);

    const scale = 0.5;
    const out = document.createElement('canvas');
    out.width = FACE_PX_W * scale; out.height = FACE_PX_H * scale;
    const ctx = out.getContext('2d');
    ctx.drawImage(full ? drawFullArtBase(face) : drawCardFace(face), 0, 0, out.width, out.height);
    const px = 256 * scale;
    const cx = out.width / 2 + win.x * px, cy = out.height / 2 - win.y * px;
    const w = win.w * px, h = win.h * px;
    ctx.drawImage(thumbRenderer.domElement, cx - w / 2, cy - h / 2, w, h);
    if (full) ctx.drawImage(drawFullArtOverlay(face), 0, 0, out.width, out.height);
    art.dispose();
    return out.toDataURL('image/webp', 0.85);
}
