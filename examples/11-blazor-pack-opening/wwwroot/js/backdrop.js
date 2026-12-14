// The world around the stage, one per set: Gloomwood is a dark forest at night, Skyreach is open
// sky above a sea of cloud. Everything here is scenery — far from the cards, fogged into the
// distance, and only ever moving slowly — so it sets the mood without competing with a reveal.
import * as THREE from 'three';
import { softDotTexture, canvas, canvasTexture, rand } from './kit.js';

const TAU = Math.PI * 2;
const DOME_RADIUS = 140;

/** Builds the backdrop for a set. The caller adds `group` to the scene and calls `tick` per frame. */
export function createBackdrop(setId) {
    return setId === 'skyreach' ? skyBackdrop() : forestBackdrop();
}

// ---------------------------------------------------------------------------------------------
// Shared pieces

function skyDome(top, horizon, bottom) {
    const mat = new THREE.ShaderMaterial({
        side: THREE.BackSide,
        depthWrite: false,
        fog: false,
        uniforms: {
            top: { value: new THREE.Color(top) },
            horizon: { value: new THREE.Color(horizon) },
            bottom: { value: new THREE.Color(bottom) },
        },
        vertexShader: /* glsl */`
            varying vec3 vDir;
            void main() {
                vDir = normalize(position);
                gl_Position = projectionMatrix * modelViewMatrix * vec4(position, 1.0);
            }`,
        fragmentShader: /* glsl */`
            uniform vec3 top; uniform vec3 horizon; uniform vec3 bottom;
            varying vec3 vDir;
            void main() {
                float h = vDir.y;
                vec3 c = h > 0.0 ? mix(horizon, top, pow(h, 0.55)) : mix(horizon, bottom, pow(-h, 0.45));
                gl_FragColor = vec4(c, 1.0);
            }`,
    });
    const dome = new THREE.Mesh(new THREE.SphereGeometry(DOME_RADIUS, 32, 20), mat);
    dome.renderOrder = -10;
    return dome;
}

/**
 * Glowing points animated entirely on the GPU: they drift, wrap around a box, wobble and
 * twinkle without a per-frame loop over the particles.
 */
function motes({ count, colour, size, box, centre = [0, 0, 0], drift = [0, 0, 0], wobble = 0, twinkle = 0, intensity = 1, place }) {
    const pos = new Float32Array(count * 3);
    const phase = new Float32Array(count);
    for (let i = 0; i < count; i++) {
        const p = place ? place() : [rand(-0.5, 0.5) * box[0], rand(-0.5, 0.5) * box[1], rand(-0.5, 0.5) * box[2]];
        pos[i * 3] = centre[0] + p[0];
        pos[i * 3 + 1] = centre[1] + p[1];
        pos[i * 3 + 2] = centre[2] + p[2];
        phase[i] = Math.random();
    }
    const geo = new THREE.BufferGeometry();
    geo.setAttribute('position', new THREE.BufferAttribute(pos, 3));
    geo.setAttribute('aPhase', new THREE.BufferAttribute(phase, 1));
    const mat = new THREE.ShaderMaterial({
        transparent: true,
        depthWrite: false,
        blending: THREE.AdditiveBlending,
        uniforms: {
            uTime: { value: 0 },
            uColour: { value: new THREE.Color(colour).multiplyScalar(intensity) },
            uSize: { value: size },
            uBox: { value: new THREE.Vector3(...box) },
            uCentre: { value: new THREE.Vector3(...centre) },
            uDrift: { value: new THREE.Vector3(...drift) },
            uWobble: { value: wobble },
            uTwinkle: { value: twinkle },
            uPixelRatio: { value: Math.min(window.devicePixelRatio, 2) },
        },
        vertexShader: /* glsl */`
            uniform float uTime; uniform float uSize; uniform vec3 uBox; uniform vec3 uCentre;
            uniform vec3 uDrift; uniform float uWobble; uniform float uTwinkle; uniform float uPixelRatio;
            attribute float aPhase;
            varying float vAlpha;
            void main() {
                vec3 p = position + uDrift * uTime;
                p = uCentre + mod(p - uCentre + uBox * 0.5, uBox) - uBox * 0.5;
                p += vec3(sin(uTime * 0.7 + aPhase * 37.0), 0.6 * sin(uTime * 0.9 + aPhase * 23.0), cos(uTime * 0.6 + aPhase * 29.0)) * uWobble;
                vec4 mv = modelViewMatrix * vec4(p, 1.0);
                gl_PointSize = uSize * uPixelRatio * (300.0 / -mv.z);
                gl_Position = projectionMatrix * mv;
                float tw = 0.5 + 0.5 * sin(uTime * (1.2 + aPhase * 2.5) + aPhase * 60.0);
                vAlpha = mix(1.0, tw * tw, uTwinkle);
            }`,
        fragmentShader: /* glsl */`
            uniform vec3 uColour;
            varying float vAlpha;
            void main() {
                float d = length(gl_PointCoord - 0.5);
                float a = smoothstep(0.5, 0.0, d);
                gl_FragColor = vec4(uColour * a * a * vAlpha, 1.0);
            }`,
    });
    const points = new THREE.Points(geo, mat);
    points.frustumCulled = false;
    return { object: points, tick: (t) => { mat.uniforms.uTime.value = t; } };
}

function glowSprite(colour, scale, k = 1, opacity = 1) {
    const s = new THREE.Sprite(new THREE.SpriteMaterial({
        map: softDotTexture(), color: new THREE.Color(colour).multiplyScalar(k),
        transparent: true, opacity, depthWrite: false, blending: THREE.AdditiveBlending, fog: false,
    }));
    s.scale.setScalar(scale);
    return s;
}

/** A point on a ring around the centre, anywhere between two radii. */
function ring(rMin, rMax) {
    const a = Math.random() * TAU;
    const r = Math.sqrt(rand(rMin * rMin, rMax * rMax));
    return [Math.cos(a) * r, Math.sin(a) * r];
}

function verticalGradient(stops) {
    const [c, ctx] = canvas(4, 256);
    const g = ctx.createLinearGradient(0, 0, 0, 256);
    for (const [at, colour] of stops) g.addColorStop(at, colour);
    ctx.fillStyle = g;
    ctx.fillRect(0, 0, 4, 256);
    return canvasTexture(c);
}

// ---------------------------------------------------------------------------------------------
// Gloomwood: a dark forest

function forestBackdrop() {
    const group = new THREE.Group();
    const ticks = [];
    const horizon = '#1b1233';
    const groundY = -10;

    group.add(skyDome('#05030d', horizon, '#030207'));

    // Stars, only really seen between the treetops.
    const stars = motes({
        count: 500, colour: '#d8dcff', size: 1.4, box: [1e4, 1e4, 1e4], twinkle: 0.8, intensity: 1.2,
        place: () => {
            const a = Math.random() * TAU, y = rand(0.15, 1);
            const r = Math.sqrt(1 - y * y);
            return [Math.cos(a) * r * 120, y * 120, Math.sin(a) * r * 120];
        },
    });
    group.add(stars.object);
    ticks.push(stars.tick);

    // The moon, low and behind the trees.
    const moon = new THREE.Group();
    moon.position.set(-55, 38, -95);
    const moonHalo = glowSprite('#9fa8ff', 60, 0.6, 0.5);
    moon.add(moonHalo, glowSprite('#e6eaff', 12, 1.6));
    group.add(moon);
    ticks.push((t) => { moonHalo.material.opacity = 0.45 + Math.sin(t * 0.3) * 0.06; });

    // Forest floor.
    const ground = new THREE.Mesh(new THREE.CircleGeometry(220, 48), new THREE.MeshStandardMaterial({ color: '#0d0a14', roughness: 1 }));
    ground.rotation.x = -Math.PI / 2;
    ground.position.y = groundY;
    group.add(ground);

    // Trees: a clearing around the cards, then a deep ring of tall pines fading into the fog.
    const trees = [];
    for (let i = 0; i < 170; i++) {
        const [x, z] = ring(40, 125);
        trees.push({ x, z, h: rand(26, 44), w: rand(0.7, 1.4) });
    }
    const trunkGeo = new THREE.CylinderGeometry(0.55, 1, 1, 7).translate(0, 0.5, 0);
    const coneGeo = new THREE.ConeGeometry(1, 1, 8).translate(0, 0.5, 0);
    const trunks = new THREE.InstancedMesh(trunkGeo, new THREE.MeshStandardMaterial({ color: '#140e1c', roughness: 1 }), trees.length);
    const tiers = 4;
    const needles = new THREE.InstancedMesh(coneGeo, new THREE.MeshStandardMaterial({ color: '#100c1c', roughness: 1, flatShading: true }), trees.length * tiers);
    const m = new THREE.Matrix4();
    const q = new THREE.Quaternion();
    const s = new THREE.Vector3();
    const p = new THREE.Vector3();
    trees.forEach((tree, i) => {
        m.compose(p.set(tree.x, groundY, tree.z), q.identity(), s.set(tree.w, tree.h, tree.w));
        trunks.setMatrixAt(i, m);
        for (let k = 0; k < tiers; k++) {
            const y = groundY + tree.h * (0.3 + k * 0.17);
            const r = tree.w * (6.5 - k * 1.3);
            q.setFromAxisAngle(new THREE.Vector3(0, 1, 0), Math.random() * TAU);
            m.compose(p.set(tree.x, y, tree.z), q, s.set(r, tree.h * 0.34, r));
            needles.setMatrixAt(i * tiers + k, m);
        }
    });
    group.add(trunks, needles);
    // A barely-there sway: the whole canopy leans with the wind.
    ticks.push((t) => {
        needles.rotation.z = Math.sin(t * 0.25) * 0.004;
        needles.rotation.x = Math.sin(t * 0.19 + 1) * 0.003;
    });

    // Bioluminescent mushrooms at the tree roots, breathing slowly.
    const shroomGeo = new THREE.SphereGeometry(1, 10, 6, 0, TAU, 0, Math.PI / 2);
    const shroomMat = new THREE.MeshBasicMaterial({ color: new THREE.Color(2.2, 2.2, 2.2) });
    const shroomCount = 260;
    const shrooms = new THREE.InstancedMesh(shroomGeo, shroomMat, shroomCount);
    const palette = [new THREE.Color('#5cffd0'), new THREE.Color('#b77aff'), new THREE.Color('#c8ff7a')];
    for (let i = 0; i < shroomCount; i++) {
        const tree = trees[i % trees.length];
        const a = Math.random() * TAU, d = rand(1.5, 5);
        const r = rand(0.25, 0.8);
        m.compose(p.set(tree.x + Math.cos(a) * d, groundY + 0.2, tree.z + Math.sin(a) * d), q.identity(), s.set(r, r * 0.6, r));
        shrooms.setMatrixAt(i, m);
        shrooms.setColorAt(i, palette[i % palette.length]);
    }
    group.add(shrooms);
    ticks.push((t) => { shroomMat.color.setScalar(1.8 + Math.sin(t * 0.8) * 0.5); });

    // Moonlight falling through gaps in the canopy.
    const beamTex = verticalGradient([[0, '#8a86d8'], [0.7, '#2a2450'], [1, '#000000']]);
    const beams = [];
    for (let i = 0; i < 5; i++) {
        const [x, z] = ring(28, 60);
        const beam = new THREE.Mesh(new THREE.CylinderGeometry(2.5, 6, 70, 20, 1, true), new THREE.MeshBasicMaterial({
            map: beamTex, transparent: true, opacity: 0.05, blending: THREE.AdditiveBlending, depthWrite: false, side: THREE.DoubleSide, fog: false,
        }));
        beam.position.set(x, groundY + 35, z);
        beam.rotation.set(rand(-0.15, 0.15), 0, rand(-0.25, 0.1));
        beam.userData.phase = Math.random() * TAU;
        beams.push(beam);
        group.add(beam);
    }
    ticks.push((t) => { for (const b of beams) b.material.opacity = 0.04 + 0.03 * (0.5 + 0.5 * Math.sin(t * 0.35 + b.userData.phase)); });

    // Low mist drifting between the trunks.
    const mist = [];
    for (let i = 0; i < 36; i++) {
        const sprite = glowSprite('#3c2c66', rand(22, 40), 1, rand(0.12, 0.22));
        sprite.material.fog = true;
        const [x, z] = ring(18, 90);
        sprite.position.set(x, groundY + rand(1, 5), z);
        sprite.userData = { x, z, phase: Math.random() * TAU, speed: rand(0.03, 0.07) };
        mist.push(sprite);
        group.add(sprite);
    }
    ticks.push((t) => {
        for (const sp of mist) {
            const u = sp.userData;
            sp.position.x = u.x + Math.sin(t * u.speed + u.phase) * 6;
            sp.position.z = u.z + Math.cos(t * u.speed * 0.8 + u.phase) * 4;
        }
    });

    // Fireflies, near and far.
    for (const [count, size, box, centre, colour] of [
        [140, 0.55, [70, 18, 70], [0, -2, 0], '#d8ff7a'],
        [220, 0.9, [200, 22, 200], [0, -1, 0], '#c8ff6a'],
    ]) {
        const flies = motes({ count, colour, size, box, centre, drift: [0, 0.15, 0], wobble: 1.6, twinkle: 1, intensity: 2.5 });
        group.add(flies.object);
        ticks.push(flies.tick);
    }

    return {
        group,
        fog: new THREE.Fog(horizon, 38, 135),
        background: new THREE.Color('#05030d'),
        hemi: ['#b8b0ff', '#100a08', 0.6],
        reflections: { surround: '#0d0b14', panels: '#ffffff', intensity: 0.55 },
        ticks,
    };
}

// ---------------------------------------------------------------------------------------------
// Skyreach: open sky above a sea of cloud

function skyBackdrop() {
    const group = new THREE.Group();
    const ticks = [];
    const horizon = '#8fc2f2';

    group.add(skyDome('#1650b8', horizon, '#dcecfb'));

    // The sun, high and to one side.
    const sun = new THREE.Group();
    sun.position.copy(new THREE.Vector3(0.65, 0.42, -1).normalize().multiplyScalar(120));
    const sunHalo = glowSprite('#ffe2a0', 90, 0.55, 0.6);
    sun.add(sunHalo, glowSprite('#fff6dc', 16, 1.8));
    group.add(sun);
    ticks.push((t) => { sunHalo.material.opacity = 0.55 + Math.sin(t * 0.4) * 0.05; });

    const puffGeo = new THREE.SphereGeometry(1, 14, 10);
    const cloudMat = new THREE.MeshLambertMaterial({ color: '#ffffff', emissive: '#9db8dc', emissiveIntensity: 0.3 });
    const m = new THREE.Matrix4();
    const q = new THREE.Quaternion();
    const s = new THREE.Vector3();
    const p = new THREE.Vector3();

    /** A layer of cloud clusters that turns slowly about the centre: the drift. */
    const cloudLayer = (clusters, puffs, place, size, speed) => {
        const mesh = new THREE.InstancedMesh(puffGeo, cloudMat, clusters * puffs);
        let n = 0;
        for (let c = 0; c < clusters; c++) {
            const [cx, cy, cz] = place();
            const k = size();
            for (let i = 0; i < puffs; i++) {
                const r = k * rand(0.5, 1);
                m.compose(p.set(cx + rand(-1.6, 1.6) * k, cy + rand(-0.2, 0.35) * k, cz + rand(-0.8, 0.8) * k),
                    q.identity(), s.set(r * rand(1, 1.5), r * rand(0.55, 0.8), r));
                mesh.setMatrixAt(n++, m);
            }
        }
        group.add(mesh);
        const bob = Math.random() * TAU;
        ticks.push((t) => {
            mesh.rotation.y = t * speed;
            mesh.position.y = Math.sin(t * 0.15 + bob) * 0.6;
        });
        return mesh;
    };

    // The sea of cloud far below, then two drifting layers at the cards' level and above.
    cloudLayer(130, 6, () => { const [x, z] = ring(0, 170); return [x, -28 + rand(-2, 2), z]; }, () => rand(6, 11), 0.003);
    cloudLayer(14, 7, () => { const [x, z] = ring(60, 125); return [x, rand(-12, 2), z]; }, () => rand(3, 6), 0.008);
    cloudLayer(14, 6, () => { const [x, z] = ring(60, 125); return [x, rand(14, 34), z]; }, () => rand(3, 7), -0.005);

    // Floating islands, bobbing.
    const rock = new THREE.MeshStandardMaterial({ color: '#8a7660', roughness: 0.95, flatShading: true });
    const grass = new THREE.MeshStandardMaterial({ color: '#6fb256', roughness: 0.9, flatShading: true });
    const pine = new THREE.MeshStandardMaterial({ color: '#2f6e3c', roughness: 0.9, flatShading: true });
    const islands = [];
    for (let i = 0; i < 6; i++) {
        const a = (i / 6) * TAU + rand(-0.3, 0.3);
        const r = rand(75, 110);
        const isle = new THREE.Group();
        isle.position.set(Math.cos(a) * r, rand(-6, 12), Math.sin(a) * r);
        isle.scale.setScalar(rand(3.5, 7));
        const under = new THREE.Mesh(new THREE.ConeGeometry(1, 1.8, 7), rock);
        under.rotation.x = Math.PI;
        under.position.y = -0.9;
        const top = new THREE.Mesh(new THREE.CylinderGeometry(1, 1, 0.16, 7), grass);
        top.position.y = 0.05;
        isle.add(under, top);
        for (let k = 0; k < 4; k++) {
            const tree = new THREE.Mesh(new THREE.ConeGeometry(0.16, 0.55, 6), pine);
            tree.position.set(rand(-0.6, 0.6), 0.4, rand(-0.6, 0.6));
            isle.add(tree);
        }
        isle.userData = { y: isle.position.y, phase: Math.random() * TAU };
        islands.push(isle);
        group.add(isle);
    }
    ticks.push((t) => {
        for (const isle of islands) {
            isle.position.y = isle.userData.y + Math.sin(t * 0.3 + isle.userData.phase) * 1.2;
            isle.rotation.y = t * 0.02 + isle.userData.phase;
        }
    });

    // Two small flocks wheeling in the distance.
    const birdMat = new THREE.MeshBasicMaterial({ color: '#33415c', side: THREE.DoubleSide });
    const wingGeo = new THREE.PlaneGeometry(1, 0.28).translate(0.5, 0, 0);
    const flocks = [];
    for (let f = 0; f < 2; f++) {
        const flock = new THREE.Group();
        const birds = [];
        for (let b = 0; b < 7; b++) {
            const bird = new THREE.Group();
            const left = new THREE.Mesh(wingGeo, birdMat);
            const right = new THREE.Mesh(wingGeo, birdMat);
            right.rotation.y = Math.PI;
            bird.add(left, right);
            bird.position.set((b % 2 ? 1 : -1) * Math.ceil(b / 2) * 1.6, rand(-0.4, 0.4), -Math.ceil(b / 2) * 1.4);
            bird.userData = { left, right, phase: Math.random() * TAU };
            birds.push(bird);
            flock.add(bird);
        }
        flock.userData = { radius: rand(38, 55), height: rand(10, 18), speed: (f ? -1 : 1) * rand(0.05, 0.08), phase: f * Math.PI, birds };
        flocks.push(flock);
        group.add(flock);
    }
    ticks.push((t) => {
        for (const flock of flocks) {
            const u = flock.userData;
            const a = u.phase + t * u.speed;
            flock.position.set(Math.cos(a) * u.radius, u.height + Math.sin(t * 0.2 + u.phase) * 2, Math.sin(a) * u.radius);
            flock.rotation.y = -a + (u.speed > 0 ? 0 : Math.PI);
            for (const bird of u.birds) {
                const flap = Math.sin(t * 6 + bird.userData.phase) * 0.5;
                bird.userData.left.rotation.z = flap;
                bird.userData.right.rotation.z = -flap;
            }
        }
    });

    // Specks carried on the wind.
    const wind = motes({ count: 260, colour: '#ffffff', size: 0.35, box: [120, 40, 120], centre: [0, 2, 0], drift: [2.5, 0, 0.6], wobble: 0.8, intensity: 0.5 });
    group.add(wind.object);
    ticks.push(wind.tick);

    return {
        group,
        fog: new THREE.Fog(horizon, 80, 230),
        background: new THREE.Color(horizon),
        hemi: ['#e6f2ff', '#6f86a8', 1.3],
        reflections: { surround: '#6f9fd8', panels: '#fff6e6', intensity: 1.1 },
        ticks,
    };
}
