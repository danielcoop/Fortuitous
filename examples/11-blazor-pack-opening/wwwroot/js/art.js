// The card art: a small, live 3D diorama per design, modelled from primitives at runtime.
// Each card renders its scene into a texture every frame, so the art keeps moving on the card
// and shifts with parallax as the card tilts — a window into the scene, not a picture of it.
import * as THREE from 'three';
import { softDotTexture, raysTexture, canvas, canvasTexture, speckle } from './kit.js';

const TAU = Math.PI * 2;
const V2 = (x, y) => new THREE.Vector2(x, y);
const V3 = (x, y, z) => new THREE.Vector3(x, y, z);

// ---------------------------------------------------------------------------------------------
// Materials and mesh helpers

function std(color, o = {}) {
    return new THREE.MeshStandardMaterial({
        color,
        roughness: o.r ?? 0.65,
        metalness: o.m ?? 0,
        emissive: o.e ?? 0x000000,
        emissiveIntensity: o.ei ?? 1,
        flatShading: !!o.flat,
        transparent: o.o !== undefined,
        opacity: o.o ?? 1,
        side: o.side ?? THREE.FrontSide,
        map: o.map ?? null,
        emissiveMap: o.emap ?? null,
    });
}

/** Unlit and brighter than white: in an HDR target this is what blooms. */
function glow(color, k = 3, o = {}) {
    return new THREE.MeshBasicMaterial({
        color: new THREE.Color(color).multiplyScalar(k),
        transparent: o.o !== undefined || !!o.add,
        opacity: o.o ?? 1,
        blending: o.add ? THREE.AdditiveBlending : THREE.NormalBlending,
        depthWrite: !o.add,
        side: o.side ?? THREE.FrontSide,
    });
}

function m(geo, mat, x = 0, y = 0, z = 0, parent = null) {
    const o = new THREE.Mesh(geo, mat);
    o.position.set(x, y, z);
    if (parent) parent.add(o);
    return o;
}

function group(parent, x = 0, y = 0, z = 0) {
    const g = new THREE.Group();
    g.position.set(x, y, z);
    if (parent) parent.add(g);
    return g;
}

const sph = (r, w = 20, h = 14) => new THREE.SphereGeometry(r, w, h);
const cone = (r, h, s = 12, open = false) => new THREE.ConeGeometry(r, h, s, 1, open);
const cyl = (rt, rb, h, s = 16, open = false) => new THREE.CylinderGeometry(rt, rb, h, s, 1, open);
const cap = (r, len, s = 12) => new THREE.CapsuleGeometry(r, len, 4, s);
const tor = (R, r, rs = 8, ts = 32, arc = TAU) => new THREE.TorusGeometry(R, r, rs, ts, arc);
const ico = (r, d = 0) => new THREE.IcosahedronGeometry(r, d);
const lathe = (pts, s = 32) => new THREE.LatheGeometry(pts.map(([x, y]) => V2(x, y)), s);
const tube = (pts, r, seg = 40, rs = 8) =>
    new THREE.TubeGeometry(new THREE.CatmullRomCurve3(pts.map(([x, y, z]) => V3(x, y, z))), seg, r, rs, false);

/** A flat shape from 2D points, placed in 3D by map(u, v) → [x, y, z]. */
function planar(pts, map = (u, v) => [u, v, 0]) {
    const shape = new THREE.Shape(pts.map(([u, v]) => V2(u, v)));
    const geo = new THREE.ShapeGeometry(shape, 8);
    const pos = geo.attributes.position;
    for (let i = 0; i < pos.count; i++) {
        const [x, y, z] = map(pos.getX(i), pos.getY(i));
        pos.setXYZ(i, x, y, z);
    }
    geo.computeVertexNormals();
    return geo;
}

function mulberry(seed) {
    return () => {
        seed |= 0; seed = (seed + 0x6d2b79f5) | 0;
        let t = Math.imul(seed ^ (seed >>> 15), 1 | seed);
        t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
        return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
    };
}

function hashString(s) {
    let h = 2166136261;
    for (let i = 0; i < s.length; i++) h = Math.imul(h ^ s.charCodeAt(i), 16777619);
    return h >>> 0;
}

// ---------------------------------------------------------------------------------------------
// Reusable pieces

/** Three nested additive cones that flicker. */
function flame(parent, x, y, z, scale = 1, colours = ['#ff3d14', '#ff8a1f', '#ffe08a']) {
    const g = group(parent, x, y, z);
    g.scale.setScalar(scale);
    const layers = colours.map((c, i) => {
        const r = 0.32 - i * 0.09, h = 1.0 - i * 0.22;
        const mesh = m(cone(r, h, 14), glow(c, 1.6 + i * 1.4, { add: true, o: 0.75 - i * 0.1 }), 0, h / 2 - 0.1, 0, g);
        return mesh;
    });
    m(sph(0.26, 12, 8), glow(colours[1], 2, { add: true, o: 0.6 }), 0, 0, 0, g);
    const seed = Math.random() * 10;
    const tick = (t) => {
        layers.forEach((l, i) => {
            const f = 1 + Math.sin(t * 13 + i * 1.7 + seed) * 0.12 + Math.sin(t * 23 + seed * 2) * 0.07;
            l.scale.set(1 - (f - 1) * 0.5, f, 1 - (f - 1) * 0.5);
            l.rotation.z = Math.sin(t * 5 + i + seed) * 0.08;
        });
    };
    tick.group = g;
    return tick;
}

/** A drifting cloud of glowing points. */
function particles(parent, n, { colour, k = 2, size = 0.06, box = [4, 3, 3], centre = [0, 0, 0], vel = [0, 0.3, 0], wobble = 0.1, opacity = 0.9, seed = 1 }) {
    const rnd = mulberry(seed);
    const pos = new Float32Array(n * 3);
    const phase = new Float32Array(n);
    for (let i = 0; i < n; i++) {
        pos[i * 3] = centre[0] + (rnd() - 0.5) * box[0];
        pos[i * 3 + 1] = centre[1] + (rnd() - 0.5) * box[1];
        pos[i * 3 + 2] = centre[2] + (rnd() - 0.5) * box[2];
        phase[i] = rnd() * TAU;
    }
    const geo = new THREE.BufferGeometry();
    geo.setAttribute('position', new THREE.BufferAttribute(pos, 3));
    const mat = new THREE.PointsMaterial({
        size, map: softDotTexture(), color: new THREE.Color(colour).multiplyScalar(k),
        transparent: true, opacity, depthWrite: false, blending: THREE.AdditiveBlending,
    });
    const points = new THREE.Points(geo, mat);
    parent.add(points);
    const half = box.map((b) => b / 2);
    return (t, dt) => {
        for (let i = 0; i < n; i++) {
            for (let a = 0; a < 3; a++) {
                let v = pos[i * 3 + a] + vel[a] * dt;
                if (a !== 1) v += Math.sin(t * 1.3 + phase[i] + a) * wobble * dt;
                if (v > centre[a] + half[a]) v -= box[a];
                if (v < centre[a] - half[a]) v += box[a];
                pos[i * 3 + a] = v;
            }
        }
        geo.attributes.position.needsUpdate = true;
    };
}

function halo(parent, x, y, z, colour, size, k = 2, opacity = 1) {
    const s = new THREE.Sprite(new THREE.SpriteMaterial({
        map: softDotTexture(), color: new THREE.Color(colour).multiplyScalar(k),
        transparent: true, opacity, blending: THREE.AdditiveBlending, depthWrite: false,
    }));
    s.position.set(x, y, z);
    s.scale.setScalar(size);
    parent.add(s);
    return s;
}

function skyDome(scene, top, mid, bottom) {
    const mat = new THREE.ShaderMaterial({
        side: THREE.BackSide,
        depthWrite: false,
        fog: false,
        uniforms: {
            top: { value: new THREE.Color(top) },
            mid: { value: new THREE.Color(mid) },
            bottom: { value: new THREE.Color(bottom) },
        },
        vertexShader: `varying vec3 vDir; void main(){ vDir = normalize(position); gl_Position = projectionMatrix * modelViewMatrix * vec4(position,1.0); }`,
        fragmentShader: `uniform vec3 top; uniform vec3 mid; uniform vec3 bottom; varying vec3 vDir;
            void main(){ float h = vDir.y; vec3 c = h > 0.0 ? mix(mid, top, pow(h, 0.6)) : mix(mid, bottom, pow(-h, 0.5));
            gl_FragColor = vec4(c, 1.0);
            #include <tonemapping_fragment>
            #include <colorspace_fragment>
            }`,
    });
    const dome = new THREE.Mesh(new THREE.SphereGeometry(60, 24, 16), mat);
    scene.add(dome);
    return dome;
}

const texCache = new Map();

function cachedTexture(key, draw, repeat = 1) {
    if (texCache.has(key)) return texCache.get(key);
    const [c, ctx] = canvas(256, 256);
    draw(ctx, 256);
    const tex = canvasTexture(c);
    tex.wrapS = tex.wrapT = THREE.RepeatWrapping;
    tex.repeat.set(repeat, repeat);
    tex.userData.shared = true;
    texCache.set(key, tex);
    return tex;
}

const mossTexture = () => cachedTexture('moss', (ctx, n) => {
    ctx.fillStyle = '#1c2614';
    ctx.fillRect(0, 0, n, n);
    speckle(ctx, n, n, 7000, 0.3, 17);
    const rnd = mulberry(4);
    for (let i = 0; i < 60; i++) {
        ctx.fillStyle = rnd() > 0.5 ? 'rgba(90,130,50,0.35)' : 'rgba(40,60,30,0.4)';
        ctx.beginPath();
        ctx.arc(rnd() * n, rnd() * n, 4 + rnd() * 14, 0, TAU);
        ctx.fill();
    }
}, 6);

/** Vertical gores for balloons and stripes for sails, in the colours given. */
function stripeTexture(key, colours, count = 8) {
    return cachedTexture(key, (ctx, n) => {
        const w = n / count;
        for (let i = 0; i < count; i++) {
            ctx.fillStyle = colours[i % colours.length];
            ctx.fillRect(i * w, 0, w + 1, n);
        }
        speckle(ctx, n, n, 1500, 0.12, 9);
    });
}

/** A displaced ground plane. */
function terrain(parent, size, seg, y, heightFn, mat) {
    const geo = new THREE.PlaneGeometry(size, size, seg, seg);
    geo.rotateX(-Math.PI / 2);
    const pos = geo.attributes.position;
    for (let i = 0; i < pos.count; i++) {
        pos.setY(i, heightFn(pos.getX(i), pos.getZ(i)));
    }
    geo.computeVertexNormals();
    return m(geo, mat, 0, y, 0, parent);
}

/** A recursive branch: antlers, coral, twigs. */
function branchTree(parent, depth, len, mat, tipMat, rnd, spread = 1, thickness = 0.025) {
    m(cyl(thickness * depth * 0.8, thickness * depth, len, 5), mat, 0, len / 2, 0, parent);
    const tip = group(parent, 0, len, 0);
    if (depth <= 1) {
        if (tipMat) m(sph(0.035, 6, 4), tipMat, 0, 0, 0, tip);
        return;
    }
    for (let b = 0; b < 2; b++) {
        const child = group(tip);
        child.rotation.set((rnd() - 0.5) * 0.5 * spread, 0, (b ? 1 : -1) * (0.25 + rnd() * 0.4) * spread);
        branchTree(child, depth - 1, len * 0.72, mat, tipMat, rnd, spread, thickness);
    }
}

function cloud(parent, x, y, z, scale, rnd, mat) {
    const g = group(parent, x, y, z);
    g.scale.setScalar(scale);
    for (let i = 0; i < 7; i++) {
        const r = 0.3 + rnd() * 0.3;
        m(sph(r, 14, 10), mat, (rnd() - 0.5) * 1.6, (rnd() - 0.3) * 0.3 + r * 0.3, (rnd() - 0.5) * 0.6, g);
    }
    return g;
}

/** Jagged bolts that strike every second or two and light the scene while they do. */
function lightning(scene, light, base, colour = '#e8f4ff', count = 2) {
    const bolts = [];
    for (let b = 0; b < count; b++) {
        const geo = new THREE.BufferGeometry();
        geo.setAttribute('position', new THREE.BufferAttribute(new Float32Array(16 * 3), 3));
        const mat = new THREE.LineBasicMaterial({ color: new THREE.Color(colour).multiplyScalar(4), transparent: true, opacity: 0 });
        scene.add(new THREE.Line(geo, mat));
        bolts.push({ geo, mat, strike: -10, wait: 0.5 + b * 0.9 });
    }
    return (t) => {
        let lit = false;
        for (const bolt of bolts) {
            if (t - bolt.strike > bolt.wait) {
                bolt.strike = t;
                bolt.wait = 1.2 + Math.random() * 2;
                let x = (Math.random() - 0.5) * 5, y = 3.6;
                const p = bolt.geo.attributes.position;
                for (let k = 0; k < 16; k++) {
                    p.setXYZ(k, x, y, -2.5);
                    x += (Math.random() - 0.5) * 0.6; y -= 0.33;
                }
                p.needsUpdate = true;
            }
            const on = t - bolt.strike < 0.14;
            bolt.mat.opacity = on ? 1 : 0;
            lit = lit || on;
        }
        light.intensity = lit ? base * 3 : base;
    };
}

/** Points spiralling up and in, for the secret-art scenes. */
function vortex(scene, n, colour, { radius = 2.2, height = 4, base = -1.8 } = {}) {
    const pos = new Float32Array(n * 3);
    const seeds = Array.from({ length: n }, () => [Math.random() * TAU, Math.random()]);
    const geo = new THREE.BufferGeometry();
    geo.setAttribute('position', new THREE.BufferAttribute(pos, 3));
    scene.add(new THREE.Points(geo, new THREE.PointsMaterial({
        size: 0.07, map: softDotTexture(), color: new THREE.Color(colour).multiplyScalar(3),
        transparent: true, depthWrite: false, blending: THREE.AdditiveBlending,
    })));
    return (t) => {
        seeds.forEach(([a0, u0], i) => {
            const u = (u0 + t * 0.08) % 1;
            const a = a0 + t * 1.1 + u * 6;
            const r = radius - u * radius * 0.8;
            pos[i * 3] = Math.cos(a) * r;
            pos[i * 3 + 1] = base + u * height;
            pos[i * 3 + 2] = Math.sin(a) * r * 0.6;
        });
        geo.attributes.position.needsUpdate = true;
    };
}

function raysPlane(scene, colour, x, y, z, size, opacity = 0.5) {
    return m(new THREE.PlaneGeometry(size, size), new THREE.MeshBasicMaterial({
        map: raysTexture(), color: new THREE.Color(colour).multiplyScalar(1.3),
        transparent: true, opacity, blending: THREE.AdditiveBlending, depthWrite: false,
    }), x, y, z, scene);
}

// ---------------------------------------------------------------------------------------------
// Environments

/** Gloomwood: a dark, bioluminescent forest under a violet sky. */
function gloomWorld(scene, ctx, { sky = ['#05030c', '#24163f', '#020104'], fireflies = 50, trees = true, shrooms = true } = {}) {
    skyDome(scene, ...sky);
    scene.fog = new THREE.FogExp2(sky[1], 0.085);
    scene.add(new THREE.HemisphereLight('#9a8cff', '#0a0612', 1.0));
    const moon = new THREE.DirectionalLight('#c8d4ff', 1.5);
    moon.position.set(-3, 5, -2);
    scene.add(moon);
    const fill = new THREE.PointLight('#b8ff7a', 8, 8, 1.6);
    fill.position.set(1.5, 1, 2.5);
    scene.add(fill);
    terrain(scene, 30, 40, -1.2, (x, z) => Math.sin(x * 0.9 + z * 0.4) * 0.12 + Math.cos(z * 0.7) * 0.15,
        std('#ffffff', { r: 0.95, map: mossTexture() }));

    const rnd = mulberry(ctx.seed + 7);
    if (trees) {
        const bark = std('#17111f', { r: 1 });
        const leaves = std('#120d1e', { r: 1, flat: true });
        for (let i = 0; i < 9; i++) {
            const x = -6 + i * 1.5 + (rnd() - 0.5) * 0.8, z = -4 - rnd() * 4;
            m(cyl(0.12, 0.22, 6, 7), bark, x, 1.8, z, scene);
            m(ico(1.1, 1), leaves, x, 4.4, z, scene).scale.set(1, 1.4, 1);
        }
    }
    if (shrooms) {
        const stem = std('#d8d0c0', { r: 0.8 });
        for (let i = 0; i < 12; i++) {
            const side = i % 2 ? 1 : -1;
            const x = side * (1.3 + rnd() * 1.6), z = -1.6 + rnd() * 2.2;
            const g = group(scene, x, -1.1, z);
            g.scale.setScalar(0.6 + rnd() * 0.8);
            m(cyl(0.02, 0.03, 0.16, 6), stem, 0, 0.08, 0, g);
            m(new THREE.SphereGeometry(0.08, 10, 6, 0, TAU, 0, Math.PI / 2), glow(rnd() > 0.5 ? '#7affd8' : '#c87aff', 2.2), 0, 0.15, 0, g);
        }
    }
    return [
        particles(scene, fireflies, { colour: '#d8ff7a', k: 3, size: 0.06, box: [7, 3, 5], centre: [0, 0.2, -0.5], vel: [0, 0.05, 0], wobble: 0.6, seed: ctx.seed }),
        (t) => { fill.intensity = 8 + Math.sin(t * 1.3) * 2; },
    ];
}

/** Skyreach: islands and clouds in open air. */
function skyWorld(scene, ctx, { storm = false, islands = true } = {}) {
    const sky = storm ? ['#080c1a', '#3a4868', '#0a0c14'] : ['#2a6fd8', '#bfe6ff', '#fff1d6'];
    skyDome(scene, ...sky);
    scene.fog = new THREE.Fog(sky[1], 9, 40);
    const hemi = new THREE.HemisphereLight(storm ? '#9fb8ff' : '#ffffff', storm ? '#1a2030' : '#8fb4d8', storm ? 0.8 : 1.5);
    scene.add(hemi);
    const sun = new THREE.DirectionalLight(storm ? '#b8c8ff' : '#fff2d0', storm ? 1.2 : 2.6);
    sun.position.set(3, 6, 2);
    scene.add(sun);

    const rnd = mulberry(ctx.seed + 3);
    const cloudMat = std(storm ? '#6a7488' : '#ffffff', { r: 1, e: storm ? '#20283a' : '#dfe9ff', ei: 0.25 });
    const drifting = [];
    for (let i = 0; i < 14; i++) {
        drifting.push([cloud(scene, -7 + i, -1.9 + rnd() * 0.4, -6 + rnd() * 6, 1.3 + rnd() * 0.5, rnd, cloudMat), 0.08]);
    }
    for (let i = 0; i < 6; i++) {
        drifting.push([cloud(scene, -6 + i * 2.4, 0.4 + rnd() * 1.8, -7 - rnd() * 3, 1.5 + rnd(), rnd, cloudMat), 0.15]);
    }
    if (islands && !storm) {
        const rock = std('#7a6a58', { flat: true, r: 0.9 });
        const grass = std('#6aa84f', { flat: true, r: 0.9 });
        const pine = std('#2f6a3a', { flat: true });
        for (const [x, y, z, s] of [[-3.6, 0.9, -8, 1], [3.8, 1.6, -9.5, 0.8], [5.5, -0.2, -6.5, 0.6]]) {
            const isle = group(scene, x, y, z);
            isle.scale.setScalar(s);
            const under = m(cone(1, 1.5, 7), rock, 0, -0.75, 0, isle);
            under.rotation.x = Math.PI;
            m(cyl(1, 1, 0.12, 7), grass, 0, 0.05, 0, isle);
            for (let k = 0; k < 3; k++) m(cone(0.18, 0.5, 6), pine, -0.4 + k * 0.4, 0.35, (k % 2) * 0.3, isle);
        }
    }
    const ticks = [
        particles(scene, 40, { colour: '#ffffff', k: storm ? 0.8 : 1.2, size: 0.04, box: [10, 4, 4], centre: [0, 0.5, -1], vel: [1.3, 0, 0], wobble: 0.1, opacity: 0.5, seed: ctx.seed }),
        (t, dt) => {
            for (const [c, speed] of drifting) {
                c.position.x += speed * dt;
                if (c.position.x > 9) c.position.x -= 18;
            }
        },
    ];
    if (storm) {
        ticks.push(lightning(scene, hemi, 0.8));
        ticks.push(particles(scene, 160, { colour: '#a8c8ff', k: 0.8, size: 0.03, box: [8, 6, 4], centre: [0, 1, -0.5], vel: [-0.6, -4, 0], wobble: 0, opacity: 0.6, seed: 5 }));
    }
    return ticks;
}

// ---------------------------------------------------------------------------------------------
// Gloomwood designs

function lanternMoth(scene, ctx) {
    const ticks = gloomWorld(scene, ctx);
    const moth = group(scene, 0, 0.35, 0);
    const fur = std('#6b5a7a', { r: 0.9 });
    m(sph(0.16), fur, 0, 0.05, 0, moth).scale.set(1, 1.2, 1);
    m(sph(0.11), fur, 0, 0.28, 0.04, moth);
    for (const s of [-1, 1]) {
        m(sph(0.045, 10, 8), std('#111', { r: 0.2 }), s * 0.07, 0.3, 0.12, moth);
        m(tube([[s * 0.03, 0.36, 0.06], [s * 0.15, 0.55, 0.1], [s * 0.26, 0.63, 0.05]], 0.012, 12, 4), fur, 0, 0, 0, moth);
    }
    const abdomen = m(sph(0.15), glow('#d8ff6a', 3), 0, -0.28, -0.02, moth);
    abdomen.scale.set(1, 1.9, 1);
    halo(moth, 0, -0.3, 0, '#c8ff5a', 1.6, 1.6, 0.8);
    const lamp = new THREE.PointLight('#d8ff6a', 6, 4, 1.6);
    lamp.position.set(0, -0.3, 0.2);
    moth.add(lamp);

    const wingMat = std('#cbb8ef', { side: THREE.DoubleSide, r: 0.8, e: '#5a3f8a', ei: 0.35, o: 0.92 });
    const upperGeo = planar([[0, 0], [0.35, 0.42], [0.85, 0.5], [1.0, 0.25], [0.8, -0.05], [0.3, -0.12]]);
    const lowerGeo = planar([[0, -0.05], [0.55, -0.2], [0.7, -0.55], [0.4, -0.7], [0.12, -0.4]]);
    const wings = [];
    for (const s of [-1, 1]) {
        const pivot = group(moth, s * 0.08, 0.08, 0);
        pivot.scale.x = s;
        const upper = m(upperGeo, wingMat, 0, 0, 0, pivot);
        m(new THREE.CircleGeometry(0.11, 20), glow('#ffcf5a', 2.2, { side: THREE.DoubleSide }), 0.6, 0.22, 0.005, upper);
        m(new THREE.CircleGeometry(0.05, 16), std('#1a0f2a', { side: THREE.DoubleSide }), 0.6, 0.22, 0.008, upper);
        m(lowerGeo, wingMat, 0, 0, 0, pivot);
        wings.push([pivot, s]);
    }
    ticks.push((t) => {
        moth.position.set(Math.sin(t * 0.8) * 0.25, 0.35 + Math.sin(t * 1.7) * 0.12, 0);
        moth.rotation.y = Math.sin(t * 0.6) * 0.3;
        wings.forEach(([p, s]) => { p.rotation.y = s * (0.2 + Math.sin(t * 11) * 0.55); });
        lamp.intensity = 6 + Math.sin(t * 3) * 1.5;
    });
    return { ticks, cam: [0, 0.45, 4.0], look: [0, 0.25, 0] };
}

function mossbackToad(scene, ctx) {
    const ticks = gloomWorld(scene, ctx);
    const rnd = mulberry(41);
    const bark = std('#3a2a1e', { r: 0.95, flat: true });
    m(cyl(0.95, 1.1, 0.5, 14), bark, 0, -1.0, 0, scene);
    m(cyl(0.93, 0.93, 0.02, 14), std('#8a6a4a', { r: 0.9 }), 0, -0.74, 0, scene);

    const toad = group(scene, 0, -0.45, 0);
    toad.rotation.y = -0.25;
    const skin = std('#5d6b2c', { r: 0.7, flat: true });
    m(ico(0.6, 2), skin, 0, 0.2, 0, toad).scale.set(1.25, 0.75, 1);
    m(sph(0.5), std('#c8b878', { r: 0.8 }), 0, 0.05, 0.2, toad).scale.set(1.1, 0.55, 0.85);
    m(sph(0.42), skin, 0, 0.35, 0.42, toad).scale.set(1.1, 0.7, 0.9);
    const eyes = [];
    for (const s of [-1, 1]) {
        m(sph(0.14), skin, s * 0.24, 0.6, 0.45, toad);
        const eye = group(toad, s * 0.24, 0.63, 0.52);
        m(sph(0.11, 16, 12), std('#e8c84a', { e: '#806010', ei: 0.5, r: 0.2 }), 0, 0, 0, eye);
        m(new THREE.BoxGeometry(0.1, 0.03, 0.02), std('#050505'), 0, 0, 0.105, eye);
        eyes.push(eye);
        const front = m(cap(0.08, 0.25), skin, s * 0.45, -0.05, 0.45, toad);
        front.rotation.z = s * 0.3;
        m(sph(0.28), skin, s * 0.62, 0, -0.1, toad).scale.set(0.8, 0.7, 1.2);
    }
    const mouth = m(tor(0.3, 0.015, 6, 24, Math.PI * 0.8), std('#2a2a10'), 0, 0.3, 0.62, toad);
    mouth.rotation.z = Math.PI * 1.1;
    const throat = m(sph(0.2), std('#e0d098', { r: 0.6 }), 0, 0.12, 0.6, toad);
    const mossCols = ['#4f7a2a', '#6a9a3a', '#3a5a20'];
    for (let i = 0; i < 34; i++) {
        const u = rnd() * 0.85, a = rnd() * TAU;
        const x = Math.cos(a) * u * 0.62, z = Math.sin(a) * u * 0.48 - 0.08;
        m(sph(0.05 + rnd() * 0.07, 8, 6), std(mossCols[i % 3], { r: 1, flat: true }), x, 0.2 + 0.44 * Math.sqrt(1 - u * u), z, toad);
    }
    for (let i = 0; i < 4; i++) {
        const g = group(toad, -0.3 + i * 0.2, 0.62, -0.1 - (i % 2) * 0.15);
        m(cyl(0.015, 0.02, 0.14, 6), std('#e8e0d0'), 0, 0.07, 0, g);
        m(new THREE.SphereGeometry(0.06, 10, 6, 0, TAU, 0, Math.PI / 2), glow('#7affd8', 2.4), 0, 0.14, 0, g);
    }
    ticks.push((t) => {
        const puff = 1 + Math.max(0, Math.sin(t * 2.2)) * 0.6;
        throat.scale.set(1.2 * puff, 0.7 * puff, 0.8 * puff);
        const blink = (t % 4.1) < 0.14 ? 0.1 : 1;
        eyes.forEach((e) => { e.scale.y = blink; });
        toad.scale.y = 1 + Math.sin(t * 1.1) * 0.02;
    });
    return { ticks, cam: [0, 0.35, 3.9], look: [0, -0.3, 0] };
}

function capSprout(scene, ctx) {
    const ticks = gloomWorld(scene, ctx);
    const sp = group(scene, 0, -0.55, 0);
    const flesh = std('#efe4cc', { r: 0.8 });
    m(cyl(0.22, 0.28, 0.7, 20), flesh, 0, 0.35, 0, sp);
    const capMesh = m(new THREE.SphereGeometry(0.55, 28, 14, 0, TAU, 0, Math.PI / 2), std('#a8306a', { r: 0.5, e: '#5a0a3a', ei: 0.35 }), 0, 0.68, 0, sp);
    capMesh.scale.y = 0.75;
    const gills = m(new THREE.CircleGeometry(0.54, 28), std('#d8b8a0', { side: THREE.DoubleSide }), 0, 0.68, 0, sp);
    gills.rotation.x = Math.PI / 2;
    for (let i = 0; i < 9; i++) {
        const phi = 0.3 + (i % 3) * 0.35, theta = i * 2.3;
        m(sph(0.05 + (i % 2) * 0.03, 8, 6), glow('#f4ffd8', 1.8),
            Math.sin(phi) * Math.cos(theta) * 0.55, 0.68 + Math.cos(phi) * 0.55 * 0.75, Math.sin(phi) * Math.sin(theta) * 0.55, sp);
    }
    for (const s of [-1, 1]) {
        m(sph(0.045, 10, 8), std('#111'), s * 0.09, 0.47, 0.25, sp);
        m(sph(0.015, 6, 4), glow('#ffffff', 3), s * 0.09 + 0.015, 0.49, 0.29, sp);
        m(sph(0.04, 8, 6), std('#ff9ab0'), s * 0.16, 0.39, 0.23, sp).scale.z = 0.4;
        const arm = m(cap(0.04, 0.18), flesh, s * 0.29, 0.33, 0, sp);
        arm.rotation.z = s * 0.9;
    }
    const smile = m(tor(0.04, 0.01, 6, 12, Math.PI), std('#3a1a1a'), 0, 0.38, 0.27, sp);
    smile.rotation.z = Math.PI;
    const legs = [];
    for (const s of [-1, 1]) {
        const leg = group(sp, s * 0.1, 0.02, 0);
        m(cap(0.05, 0.14), flesh, 0, -0.09, 0, leg);
        legs.push([leg, s]);
    }
    ticks.push(particles(scene, 30, { colour: '#e8ffb0', k: 2, size: 0.04, box: [1.2, 1.4, 1.2], centre: [0, 0.6, 0], vel: [0, 0.25, 0], wobble: 0.4, seed: 7 }));
    ticks.push((t) => {
        const hop = Math.abs(Math.sin(t * 3));
        sp.position.y = -0.55 + hop * 0.15;
        sp.rotation.y = Math.sin(t * 0.8) * 0.5;
        capMesh.scale.y = 0.75 * (1 - (1 - hop) * 0.08);
        legs.forEach(([l, s]) => { l.rotation.x = Math.sin(t * 6 + (s > 0 ? 0 : Math.PI)) * 0.5; });
    });
    return { ticks, cam: [0, 0.3, 3.7], look: [0, -0.05, 0] };
}

function wispFox(scene, ctx) {
    const ticks = gloomWorld(scene, ctx);
    const fox = group(scene, -0.15, -0.6, 0);
    fox.rotation.y = 0.55;
    const fur = std('#cfd8f0', { r: 0.6, e: '#6f8fff', ei: 0.3 });
    m(cap(0.24, 0.45), fur, 0, 0.32, 0, fox).rotation.z = 0.9;
    m(sph(0.2), std('#f4f6ff', { r: 0.6 }), 0.22, 0.45, 0, fox);
    const head = group(fox, 0.38, 0.8, 0);
    m(sph(0.2), fur, 0, 0, 0, head);
    m(cone(0.09, 0.28, 10), fur, 0.22, -0.04, 0, head).rotation.z = -Math.PI / 2;
    m(sph(0.03, 8, 6), std('#111'), 0.36, -0.04, 0, head);
    for (const s of [-1, 1]) {
        const ear = m(cone(0.08, 0.24, 4), fur, -0.02, 0.21, s * 0.1, head);
        ear.rotation.x = s * 0.25;
        m(sph(0.03, 8, 6), glow('#7ff6ff', 5), 0.14, 0.05, s * 0.1, head);
        m(cyl(0.04, 0.035, 0.45, 8), fur, 0.26, 0.05, s * 0.1, fox);
        m(sph(0.2), fur, -0.15, 0.12, s * 0.14, fox).scale.set(1, 0.8, 0.6);
    }
    const tailMat = glow('#8fe8ff', 1.6, { add: true, o: 0.7 });
    const tail = [];
    for (let i = 0; i < 12; i++) tail.push(m(sph(0.15 - i * 0.008, 12, 8), tailMat, 0, 0, 0, fox));
    const tip = halo(fox, 0, 0, 0, '#bff8ff', 0.8, 2, 0.9);
    ticks.push(particles(scene, 30, { colour: '#8fe8ff', k: 2, size: 0.05, box: [1.6, 1.6, 1.2], centre: [-0.7, 0.4, 0], vel: [0, 0.2, 0], wobble: 0.6, seed: 12 }));
    ticks.push((t) => {
        tail.forEach((sp, i) => {
            const u = i / (tail.length - 1);
            sp.position.set(-0.3 - u * 0.55 + Math.sin(t * 2 + u * 3) * 0.08 * u, 0.15 + u * u * 1.05, Math.sin(t * 1.5 + u * 4) * 0.15 * u);
        });
        tip.position.copy(tail[tail.length - 1].position);
        head.rotation.z = Math.sin(t * 0.9) * 0.1;
        head.rotation.y = Math.sin(t * 0.6) * 0.25;
    });
    return { ticks, cam: [0, 0.35, 3.8], look: [-0.1, -0.05, 0] };
}

function hollowStag(scene, ctx) {
    const ticks = gloomWorld(scene, ctx);
    const rnd = mulberry(23);
    const stag = group(scene, -0.1, -0.15, 0);
    stag.rotation.y = -0.5;
    const bark = std('#3b3048', { r: 0.85, flat: true });
    m(cap(0.3, 0.4), bark, -0.32, 0.25, 0, stag).rotation.z = Math.PI / 2;
    const core = m(sph(0.13), glow('#9affd8', 3.5), 0.2, 0.25, 0, stag);
    halo(stag, 0.2, 0.25, 0, '#7affd8', 1.2, 1.5, 0.8);
    for (const x of [0.02, 0.18, 0.34]) m(tor(0.29, 0.025, 6, 20), bark, x, 0.25, 0, stag).rotation.y = Math.PI / 2;
    m(cyl(0.05, 0.05, 0.5, 6), bark, 0.18, 0.52, 0, stag).rotation.z = Math.PI / 2;
    m(cyl(0.12, 0.17, 0.6, 8), bark, 0.55, 0.6, 0, stag).rotation.z = -0.6;
    const head = group(stag, 0.78, 0.92, 0);
    m(sph(0.16), bark, 0, 0, 0, head).scale.set(1.4, 0.9, 0.9);
    m(cone(0.08, 0.25, 8), bark, 0.27, -0.04, 0, head).rotation.z = -Math.PI / 2;
    const tipMat = glow('#9affd8', 2.5);
    for (const s of [-1, 1]) {
        m(sph(0.03, 8, 6), glow('#9affd8', 5), 0.09, 0.04, s * 0.12, head);
        const antler = group(head, -0.02, 0.1, s * 0.08);
        antler.rotation.set(s * 0.5, 0, 0.35);
        branchTree(antler, 4, 0.28, bark, tipMat, rnd, 1, 0.012);
    }
    for (const [x, z] of [[0.4, 0.15], [0.4, -0.15], [-0.42, 0.15], [-0.42, -0.15]]) {
        m(cyl(0.05, 0.035, 0.75, 6), bark, x, -0.35, z, stag);
    }
    for (let i = 0; i < 5; i++) m(new THREE.BoxGeometry(0.08, 0.02, 0.01), glow('#9affd8', 2.4), -0.5 + i * 0.08, 0.3 + (i % 2) * 0.06, 0.31, stag);
    ticks.push((t) => {
        head.rotation.z = Math.sin(t * 0.9) * 0.08;
        core.scale.setScalar(1 + Math.sin(t * 2.4) * 0.15);
    });
    return { ticks, cam: [0, 0.45, 4.3], look: [0, 0.2, 0] };
}

function thornweaver(scene, ctx) {
    const ticks = gloomWorld(scene, ctx);
    const silk = new THREE.LineBasicMaterial({ color: new THREE.Color('#e0e8ff').multiplyScalar(1.6), transparent: true, opacity: 0.6, blending: THREE.AdditiveBlending });
    const centre = V3(0, 0.55, -0.7);
    const radial = [];
    for (let i = 0; i < 14; i++) {
        const a = (i / 14) * TAU;
        radial.push(centre.clone(), centre.clone().add(V3(Math.cos(a) * 1.9, Math.sin(a) * 1.6, 0)));
    }
    scene.add(new THREE.LineSegments(new THREE.BufferGeometry().setFromPoints(radial), silk));
    const spiral = [];
    for (let k = 0; k <= 400; k++) {
        const a = k * 0.12, r = 0.12 + k * 0.0042;
        spiral.push(centre.clone().add(V3(Math.cos(a) * r * 1.15, Math.sin(a) * r, 0)));
    }
    scene.add(new THREE.Line(new THREE.BufferGeometry().setFromPoints(spiral), silk));
    for (let k = 20; k < 400; k += 37) m(sph(0.025, 6, 4), glow('#bff8ff', 3), spiral[k].x, spiral[k].y, spiral[k].z + 0.01, scene);
    scene.add(new THREE.Line(new THREE.BufferGeometry().setFromPoints([centre, V3(0, 4, -0.7)]), silk));

    const spider = group(scene, 0, 0.45, -0.5);
    const chitin = std('#2a1a3a', { r: 0.35, m: 0.2 });
    m(sph(0.32), chitin, 0, 0.28, -0.05, spider).scale.set(1, 1.15, 1.1);
    for (const [y, sc] of [[0.42, 1], [0.24, 0.8]]) {
        const mark = m(cone(0.07 * sc, 0.12 * sc, 3), glow('#ff5ad1', 2.6), 0, y, 0.3, spider);
        mark.rotation.z = y > 0.3 ? Math.PI : 0;
    }
    m(sph(0.18), chitin, 0, -0.1, 0.1, spider);
    for (let i = 0; i < 6; i++) m(sph(0.022, 6, 4), glow('#ff5ad1', 4), (i % 3 - 1) * 0.05, -0.04 + Math.floor(i / 3) * 0.04, 0.26, spider);
    const legs = [];
    const upperGeo = cyl(0.022, 0.018, 0.42, 5).translate(0, 0.21, 0);
    const lowerGeo = cyl(0.016, 0.006, 0.55, 5).translate(0, 0.275, 0);
    for (const s of [-1, 1]) {
        for (let i = 0; i < 4; i++) {
            const hip = group(spider, s * 0.1, -0.1, 0.12 - i * 0.05);
            hip.rotation.set(0.25, 0, -s * (0.5 + i * 0.5));
            m(upperGeo, chitin, 0, 0, 0, hip);
            const knee = group(hip, 0, 0.42, 0);
            knee.rotation.z = s * 1.7;
            m(lowerGeo, chitin, 0, 0, 0, knee);
            legs.push([knee, s, i]);
        }
    }
    for (const side of [-1, 1]) {
        const vine = m(tube([[side * 2.4, -1.1, 0.4], [side * 1.6, -0.9, 0.6], [side * 1.0, -1.1, 0.9], [side * 0.6, -1.15, 1.3]], 0.05, 24, 6), std('#2a3a1a', { r: 0.9 }), 0, 0, 0, scene);
        void vine;
        for (let k = 0; k < 6; k++) {
            const th = m(cone(0.03, 0.14, 5), std('#4a3a2a'), side * (2.2 - k * 0.3), -0.95 - (k % 2) * 0.1, 0.45 + k * 0.12, scene);
            th.rotation.z = side * (0.6 + (k % 3) * 0.3);
        }
    }
    ticks.push((t) => {
        spider.position.y = 0.45 + Math.sin(t * 0.9) * 0.05;
        legs.forEach(([knee, s, i]) => { knee.rotation.z = s * (1.7 + Math.sin(t * 4 + i * 1.3) * 0.08); });
    });
    return { ticks, cam: [0, 0.5, 3.9], look: [0, 0.4, 0] };
}

function rootmother(scene, ctx) {
    const ticks = gloomWorld(scene, ctx, { shrooms: false });
    const rnd = mulberry(61);
    const tree = group(scene, 0, -0.35, -0.2);
    const bark = std('#4a3a2c', { r: 0.95, flat: true });
    m(cyl(0.45, 0.75, 2.3, 10), bark, 0, 0.6, 0, tree);
    for (const s of [-1, 1]) {
        m(sph(0.1), std('#0a0604'), s * 0.18, 0.95, 0.42, tree);
        m(sph(0.05), glow('#c8ff7a', 4), s * 0.18, 0.95, 0.49, tree);
        m(new THREE.BoxGeometry(0.24, 0.06, 0.1), bark, s * 0.18, 1.1, 0.44, tree).rotation.z = -s * 0.25;
    }
    m(tor(0.14, 0.035, 6, 16, Math.PI), std('#120a06'), 0, 0.68, 0.48, tree).rotation.z = Math.PI;
    const leaves = std('#2f5a2f', { flat: true, r: 0.9 });
    const arms = [];
    for (const s of [-1, 1]) {
        const arm = group(tree, s * 0.35, 1.0, 0);
        m(tube([[0, 0, 0], [s * 0.55, 0.3, 0.1], [s * 0.95, 0.15, 0.25], [s * 1.15, 0.4, 0.3]], 0.09, 20, 6), bark, 0, 0, 0, arm);
        for (let k = 0; k < 3; k++) m(ico(0.2, 1), leaves, s * (1.05 + k * 0.1), 0.45 + k * 0.08, 0.3 - k * 0.1, arm);
        m(sph(0.05, 8, 6), glow('#ff9a5a', 3), s * 1.1, 0.3, 0.45, arm);
        arms.push([arm, s]);
    }
    const canopy = group(tree, 0, 2.0, 0);
    for (let i = 0; i < 8; i++) {
        const a = (i / 8) * TAU;
        m(ico(0.45, 1), leaves, Math.cos(a) * 0.55, (i % 2) * 0.25, Math.sin(a) * 0.4, canopy);
    }
    for (let i = 0; i < 5; i++) {
        const x = -0.6 + i * 0.3;
        m(new THREE.BoxGeometry(0.004, 0.35, 0.004), std('#222'), x, -0.45, 0.45, canopy);
        m(sph(0.05, 8, 6), glow('#ffd27a', 3), x, -0.65, 0.45, canopy);
    }
    for (let i = 0; i < 7; i++) {
        const a = (i / 7) * TAU + 0.3;
        m(tube([[Math.cos(a) * 0.5, -0.45, Math.sin(a) * 0.5], [Math.cos(a) * 1.0, -0.75, Math.sin(a) * 0.9], [Math.cos(a) * 1.6, -0.9, Math.sin(a) * 1.3]], 0.07, 16, 5), bark, 0, 0, 0, tree);
    }
    ticks.push(particles(scene, 40, { colour: '#9ad84a', k: 1.2, size: 0.06, box: [5, 4, 3], centre: [0, 0.8, 0], vel: [0.05, -0.2, 0], wobble: 0.6, opacity: 0.8, seed: 31 }));
    ticks.push((t) => {
        arms.forEach(([a, s]) => { a.rotation.z = s * Math.sin(t * 0.7) * 0.06; });
        canopy.rotation.z = Math.sin(t * 0.5) * 0.03;
        tree.rotation.y = Math.sin(t * 0.3) * 0.08;
        void rnd;
    });
    return { ticks, cam: [0, 0.6, 5.0], look: [0, 0.55, 0] };
}

function fungalBellringer(scene, ctx) {
    const ticks = gloomWorld(scene, ctx);
    const tower = group(scene, 0, -1.15, 0);
    m(lathe([[0.001, 0], [0.32, 0], [0.24, 0.4], [0.19, 1.2], [0.15, 2.2], [0.1, 2.6]], 20), std('#d8cfb8', { r: 0.8 }), 0, 0, 0, tower);
    m(new THREE.BoxGeometry(0.14, 0.24, 0.02), glow('#ffd27a', 2), 0, 0.16, 0.3, tower);
    for (const y of [0.7, 1.45]) m(sph(0.04, 8, 6), glow('#ffd27a', 2.5), 0.1, y, 0.18, tower);
    const bellGeo = lathe([[0.001, 0.02], [0.05, 0.015], [0.07, -0.07], [0.12, -0.2], [0.11, -0.22], [0.001, -0.18]], 14);
    const gold = std('#d8b050', { m: 0.9, r: 0.25, side: THREE.DoubleSide });
    const bells = [];
    [[1.0, 0.9, '#5a2a8a'], [1.75, 0.7, '#6a3a9a'], [2.45, 0.45, '#7a4aaa']].forEach(([y, r, col], tier) => {
        const capMesh = m(new THREE.SphereGeometry(r, 24, 10, 0, TAU, 0, Math.PI / 2), std(col, { r: 0.5, e: '#2a0a4a', ei: 0.4 }), 0, y, 0, tower);
        capMesh.scale.y = 0.45;
        const gills = m(new THREE.CircleGeometry(r, 24), std('#b8a8c8', { side: THREE.DoubleSide }), 0, y, 0, tower);
        gills.rotation.x = Math.PI / 2;
        for (let i = 0; i < 6; i++) {
            const a = i * 1.1 + tier;
            m(sph(0.04, 6, 4), glow('#c8ff7a', 2.4), Math.cos(a) * r * 0.6, y + r * 0.3, Math.sin(a) * r * 0.6, tower);
        }
        const n = tier === 2 ? 3 : 5;
        for (let i = 0; i < n; i++) {
            const a = (i / n) * TAU + tier * 0.5;
            const pivot = group(tower, Math.cos(a) * r * 0.85, y - 0.02, Math.sin(a) * r * 0.85);
            m(bellGeo, gold, 0, -0.04, 0, pivot);
            m(sph(0.025, 6, 4), std('#5a4a2a'), 0, -0.2, 0, pivot);
            bells.push([pivot, i + tier * 3]);
        }
    });
    ticks.push(particles(scene, 50, { colour: '#c8a8ff', k: 2.2, size: 0.05, box: [2.5, 3.5, 2], centre: [0, 0.6, 0], vel: [0, 0.3, 0], wobble: 0.5, seed: 19 }));
    ticks.push((t) => {
        bells.forEach(([p, i]) => { p.rotation.z = Math.sin(t * 2.2 + i) * 0.35; p.rotation.x = Math.cos(t * 1.7 + i) * 0.2; });
        tower.rotation.z = Math.sin(t * 0.6) * 0.015;
    });
    return { ticks, cam: [0, 0.4, 5.2], look: [0, 0.15, 0] };
}

/** The Owl Queen, shared by her regular and secret printings. */
function owl(parent, { bright = 1, spread = 0.15 } = {}) {
    const plum = std('#3a2c52', { r: 0.85 });
    const pale = std('#d8cbe8', { r: 0.9, side: THREE.DoubleSide });
    const silver = std('#d8dce8', { m: 1, r: 0.2 });
    const bird = group(parent);
    m(sph(0.5, 24, 18), plum, 0, 0, 0, bird).scale.set(0.95, 1.2, 0.85);
    m(sph(0.42), pale, 0, -0.08, 0.18, bird).scale.set(0.85, 1.05, 0.6);
    for (let i = 0; i < 9; i++) m(sph(0.025, 6, 4), std('#5a4a72'), (i % 3 - 1) * 0.12, -0.1 - Math.floor(i / 3) * 0.13, 0.43, bird);
    const head = group(bird, 0, 0.62, 0.02);
    m(sph(0.4, 24, 18), plum, 0, 0, 0, head).scale.set(1.1, 0.9, 0.95);
    const eyes = [];
    for (const s of [-1, 1]) {
        const disc = m(new THREE.CircleGeometry(0.2, 24), pale, s * 0.17, 0.02, 0.33, head);
        disc.rotation.y = s * 0.25;
        const eye = group(head, s * 0.17, 0.03, 0.36);
        m(sph(0.11, 16, 12), glow('#ffb43a', 3 * bright), 0, 0, 0, eye);
        m(sph(0.06, 12, 8), std('#050308'), 0, 0, 0.08, eye);
        eyes.push(eye);
        const tuft = m(cone(0.07, 0.3, 5), plum, s * 0.27, 0.36, 0, head);
        tuft.rotation.z = -s * 0.45;
    }
    m(cone(0.05, 0.16, 4), std('#d8b050', { m: 0.6, r: 0.3 }), 0, -0.08, 0.42, head).rotation.x = Math.PI / 2 + 0.4;
    const crown = group(head, 0, 0.34, 0.02);
    m(tor(0.17, 0.02, 6, 24), silver, 0, 0, 0, crown).rotation.x = Math.PI / 2;
    for (let i = 0; i < 5; i++) {
        const a = (i / 5) * Math.PI + Math.PI;
        m(cone(0.025, 0.16 + (i === 2 ? 0.08 : 0), 6), silver, Math.cos(a) * 0.17, 0.08, -Math.sin(a) * 0.17, crown);
    }
    m(sph(0.035, 8, 6), glow('#c8ff7a', 4 * bright), 0, 0.05, 0.17, crown);

    const featherGeo = cone(0.17, 1.0, 6).translate(0, 0.5, 0).scale(1, 1, 0.2);
    const wings = [];
    for (const s of [-1, 1]) {
        const pivot = group(bird, s * 0.4, 0.25, -0.05);
        for (let i = 0; i < 8; i++) {
            const col = new THREE.Color('#3a2c52').lerp(new THREE.Color('#9a88c0'), i / 10);
            const f = m(featherGeo, std(col, { r: 0.8 }), 0, 0, 0, pivot);
            f.scale.y = 0.75 + i * 0.05;
            f.userData.i = i;
        }
        wings.push([pivot, s]);
    }
    for (let i = 0; i < 5; i++) {
        const tail = m(featherGeo, plum, (i - 2) * 0.08, -0.45, -0.25, bird);
        tail.rotation.z = Math.PI + (i - 2) * 0.15;
        tail.scale.y = 0.6;
    }
    const placeWings = (k) => {
        wings.forEach(([p, s]) => {
            p.children.forEach((f) => {
                const i = f.userData.i;
                const folded = -s * (2.6 - i * 0.05);
                const open = -s * (0.95 + i * 0.11);
                f.rotation.z = folded + (open - folded) * k;
            });
        });
    };
    return (t) => {
        const turn = Math.sin(t * 0.45);
        head.rotation.y = Math.sign(turn) * Math.pow(Math.abs(turn), 0.4) * 0.45;
        const blink = (t % 4.6) < 0.13 ? 0.1 : 1;
        eyes.forEach((e) => { e.scale.y = blink; });
        placeWings(spread + (spread > 0.5 ? Math.sin(t * 2.4) * 0.15 : Math.max(0, Math.sin(t * 0.8)) * 0.05));
        bird.position.y = Math.sin(t * 1.2) * (spread > 0.5 ? 0.12 : 0.02);
    };
}

function morrowgaze(scene, ctx) {
    const ticks = gloomWorld(scene, ctx, { shrooms: false });
    m(new THREE.CircleGeometry(1.3, 48), glow('#ece6ff', 1.5), 1.1, 1.6, -4.5, scene);
    halo(scene, 1.1, 1.6, -4.4, '#b8a8ff', 5, 1, 0.7);
    m(tube([[-2.6, -0.85, 0], [-1, -0.78, 0.1], [0.3, -0.74, 0], [2.4, -0.9, -0.2]], 0.12, 30, 8), std('#2a2030', { r: 1, flat: true }), 0, 0, 0, scene);
    for (let i = 0; i < 6; i++) m(ico(0.12, 0), std('#2a4a2a', { flat: true }), -2 + i * 0.8, -0.7, 0.1, scene);
    const perch = group(scene, 0, 0.05, 0);
    ticks.push(owl(perch, { bright: 1, spread: 0.12 }));
    for (const s of [-1, 1]) m(cone(0.03, 0.12, 4), std('#d8b050'), s * 0.12, -0.6, 0.12, perch).rotation.x = Math.PI / 2;
    return { ticks, cam: [0, 0.4, 4.4], look: [0, 0.25, 0] };
}

function morrowgazeMoonbound(scene, ctx) {
    skyDome(scene, '#02010a', '#1a1040', '#000000');
    scene.add(new THREE.HemisphereLight('#c8b8ff', '#05030c', 1.1));
    const ticks = [];
    ticks.push(particles(scene, 180, { colour: '#f0ecff', k: 1.4, size: 0.035, box: [14, 14, 4], centre: [0, 0, -6], vel: [0, 0, 0], wobble: 0.03, seed: 8 }));
    m(new THREE.CircleGeometry(2.3, 64), glow('#f0ecff', 1.6), 0, 0.9, -3.5, scene);
    halo(scene, 0, 0.9, -3.4, '#a890ff', 8, 1.2, 0.8);
    const rays = raysPlane(scene, '#c8b8ff', 0, 0.9, -3.3, 9, 0.4);
    ticks.push((t) => { rays.rotation.z = t * 0.1; });
    [[2.7, 0.3, '#c87aff'], [3.1, -0.25, '#9affd8'], [3.5, 0.15, '#ffd27a']].forEach(([r, tilt, col], i) => {
        const ring = group(scene, 0, 0.9, -3);
        ring.rotation.x = tilt;
        m(tor(r, 0.015, 4, 96), glow(col, 2, { add: true, o: 0.8 }), 0, 0, 0, ring);
        for (let k = 0; k < 12; k++) {
            const a = (k / 12) * TAU;
            m(new THREE.BoxGeometry(0.12, 0.05, 0.01), glow(col, 2.6), Math.cos(a) * r, Math.sin(a) * r, 0, ring).rotation.z = a;
        }
        ticks.push((t) => { ring.rotation.z = t * (0.15 + i * 0.07) * (i % 2 ? -1 : 1); });
    });
    const flyer = group(scene, 0, 0.3, 0.4);
    ticks.push(owl(flyer, { bright: 1.8, spread: 1 }));
    ticks.push(vortex(scene, 200, '#c8a8ff'));
    return { ticks, cam: [0, 0.4, 6.2], look: [0, 0.4, 0], fov: 48 };
}

function gloomwoodLantern(scene, ctx) {
    const ticks = gloomWorld(scene, ctx);
    const iron = std('#2a2a30', { m: 0.8, r: 0.4 });
    m(cyl(0.05, 0.06, 3.2, 8), iron, -1.0, 0.4, -0.2, scene);
    m(cyl(0.03, 0.03, 1.1, 6), iron, -0.45, 1.95, -0.2, scene).rotation.z = Math.PI / 2;
    const lantern = group(scene, 0, 1.9, -0.2);
    lantern.scale.setScalar(1.5);
    const body = group(lantern, 0, -1.0, 0);
    for (const [x, z] of [[-0.22, -0.22], [0.22, -0.22], [-0.22, 0.22], [0.22, 0.22]]) m(new THREE.BoxGeometry(0.04, 0.65, 0.04), iron, x, 0, z, body);
    m(new THREE.BoxGeometry(0.52, 0.05, 0.52), iron, 0, -0.33, 0, body);
    m(cone(0.42, 0.32, 4), iron, 0, 0.48, 0, body).rotation.y = Math.PI / 4;
    m(tor(0.07, 0.015, 6, 16), iron, 0, 0.7, 0, body);
    m(new THREE.BoxGeometry(0.44, 0.6, 0.44), std('#d8ffe8', { o: 0.22, e: '#3aff8a', ei: 0.4, r: 0.1 }), 0, 0, 0, body);
    const fl = flame(body, 0, -0.2, 0, 0.35, ['#1aff6a', '#7aff8a', '#f4ffd8']);
    const light = new THREE.PointLight('#6aff9a', 10, 5, 1.5);
    body.add(light);
    m(new THREE.BoxGeometry(0.01, 0.62, 0.01), iron, 0, -0.42, 0, lantern);
    ticks.push((t) => {
        lantern.rotation.z = Math.sin(t * 1.1) * 0.12;
        fl(t);
        light.intensity = 10 + Math.sin(t * 9) * 2;
    });
    return { ticks, cam: [0, 0.5, 3.4], look: [0, 0.35, 0] };
}

// ---------------------------------------------------------------------------------------------
// Skyreach designs

function galeKite(scene, ctx) {
    const ticks = skyWorld(scene, ctx);
    const ray = group(scene, 0, 0.3, 0);
    ray.rotation.set(0.35, Math.PI - 0.55, 0);
    const [c, cx] = canvas(128, 128);
    cx.fillStyle = '#2fa8c0'; cx.fillRect(0, 0, 128, 128);
    cx.fillStyle = '#f4fbff';
    for (let i = 0; i < 4; i++) {
        cx.beginPath(); cx.moveTo(10, 20 + i * 28); cx.lineTo(64, 6 + i * 28); cx.lineTo(118, 20 + i * 28); cx.lineTo(64, 14 + i * 28); cx.closePath(); cx.fill();
    }
    const geo = new THREE.PlaneGeometry(2.2, 1.3, 22, 10);
    geo.rotateX(-Math.PI / 2);
    const pos = geo.attributes.position;
    for (let i = 0; i < pos.count; i++) {
        const z = pos.getZ(i);
        pos.setX(i, pos.getX(i) * (1 - Math.abs(z) / 0.66));
    }
    const base = pos.array.slice();
    m(geo, std('#ffffff', { map: canvasTexture(c), side: THREE.DoubleSide, r: 0.5 }), 0, 0, 0, ray);
    for (const s of [-1, 1]) m(sph(0.05, 8, 6), std('#0a0a0a', { r: 0.1 }), s * 0.12, 0.04, -0.45, ray);
    const tail = [];
    const bowCols = ['#ff5a4a', '#ffd23a', '#5affb0'];
    for (let i = 0; i < 16; i++) {
        const node = group(ray);
        m(sph(0.018, 6, 4), std('#e8e0d0'), 0, 0, 0, node);
        if (i % 3 === 2) {
            for (const s of [-1, 1]) m(planar([[0, 0], [s * 0.12, 0.06], [s * 0.12, -0.06]]), std(bowCols[(i / 3 | 0) % 3], { side: THREE.DoubleSide }), 0, 0, 0, node);
        }
        tail.push(node);
    }
    ticks.push((t) => {
        for (let i = 0; i < pos.count; i++) {
            const x = base[i * 3], z = base[i * 3 + 2];
            pos.setY(i, Math.sin(Math.abs(x) * 2.5 - t * 4) * 0.12 * Math.abs(x) + Math.sin(z * 3 - t * 3) * 0.03);
        }
        pos.needsUpdate = true;
        geo.computeVertexNormals();
        tail.forEach((n, i) => {
            const u = (i + 1) / tail.length;
            n.position.set(Math.sin(t * 3 - u * 6) * 0.18 * u, -u * 0.25, 0.66 + u * 2.0);
        });
        ray.position.y = 0.3 + Math.sin(t * 1.1) * 0.15;
        ray.rotation.z = Math.sin(t * 0.9) * 0.15;
    });
    return { ticks, cam: [0, 0.6, 4.2], look: [0, 0.2, 0] };
}

function cloudRam(scene, ctx) {
    const ticks = skyWorld(scene, ctx);
    const rnd = mulberry(5);
    const fluff = std('#ffffff', { r: 1, e: '#dfe9ff', ei: 0.2 });
    cloud(scene, 0, -0.95, 0, 1.0, rnd, fluff);
    const ram = group(scene, 0, -0.3, 0.2);
    ram.rotation.y = -0.5;
    const puffs = [];
    for (let i = 0; i < 18; i++) {
        const a = rnd() * TAU, b = rnd() * Math.PI;
        puffs.push(m(sph(0.2 + rnd() * 0.12, 12, 10), fluff, Math.cos(a) * Math.sin(b) * 0.55, 0.25 + Math.cos(b) * 0.3, Math.sin(a) * Math.sin(b) * 0.38, ram));
    }
    const face = std('#6a6470', { r: 0.6 });
    const head = group(ram, 0.68, 0.38, 0);
    m(sph(0.2), face, 0, 0, 0, head).scale.set(1.25, 1, 0.95);
    for (const s of [-1, 1]) {
        const horn = m(tor(0.12, 0.045, 8, 24, Math.PI * 1.6), std('#d8b070', { m: 0.6, r: 0.4 }), -0.05, 0.08, s * 0.2, head);
        horn.rotation.set(0, 0, s > 0 ? 0.5 : 0.5);
        m(sph(0.035, 8, 6), std('#ffffff'), 0.14, 0.06, s * 0.12, head);
        m(sph(0.02, 6, 4), std('#000'), 0.165, 0.06, s * 0.125, head);
        m(new THREE.BoxGeometry(0.08, 0.03, 0.05), face, 0.0, 0.12, s * 0.2, head).rotation.x = s * 0.6;
    }
    const legs = [];
    for (const [x, z] of [[0.35, 0.2], [0.35, -0.2], [-0.35, 0.2], [-0.35, -0.2]]) legs.push(m(cyl(0.045, 0.04, 0.38, 6), face, x, -0.15, z, ram));
    ticks.push(particles(scene, 50, { colour: '#7ac0ff', k: 1, size: 0.035, box: [1.8, 1.2, 1], centre: [0, -1.6, 0], vel: [0, -1.5, 0], wobble: 0, opacity: 0.8, seed: 2 }));
    ticks.push((t) => {
        ram.position.y = -0.3 + Math.abs(Math.sin(t * 2.2)) * 0.18;
        puffs.forEach((p, i) => p.scale.setScalar(1 + Math.sin(t * 2 + i) * 0.05));
        head.rotation.z = Math.sin(t * 2.2) * 0.1;
    });
    return { ticks, cam: [0, 0.3, 3.8], look: [0, -0.2, 0] };
}

function skySkiff(scene, ctx) {
    const ticks = skyWorld(scene, ctx);
    const boat = group(scene, 0, -0.35, 0);
    boat.rotation.y = -0.6;
    const wood = std('#8a5a32', { r: 0.7 });
    m(new THREE.SphereGeometry(0.6, 24, 12, 0, TAU, Math.PI / 2, Math.PI / 2), wood, 0, 0, 0, boat).scale.set(1.6, 0.55, 0.6);
    m(new THREE.BoxGeometry(1.75, 0.04, 0.6), std('#b8885a', { r: 0.8 }), 0, 0, 0, boat);
    m(cyl(0.03, 0.035, 1.3, 8), wood, 0.15, 0.65, 0, boat);
    const sailGeo = new THREE.PlaneGeometry(0.75, 0.8, 8, 8).translate(-0.4, 0, 0);
    const sailBase = sailGeo.attributes.position.array.slice();
    m(sailGeo, std('#ffffff', { map: stripeTexture('sail', ['#f4ecd8', '#e8a040'], 6), side: THREE.DoubleSide, r: 0.9 }), 0.13, 0.75, 0, boat);
    const balloon = m(sph(0.45, 24, 16), std('#ffffff', { map: stripeTexture('skiff-balloon', ['#d84a3a', '#f4ecd8'], 10), r: 0.6 }), 0.15, 1.75, 0, boat);
    balloon.scale.y = 1.2;
    const rope = new THREE.LineBasicMaterial({ color: '#5a4a3a' });
    const ropes = [];
    for (const [x, z] of [[-0.7, 0.25], [-0.7, -0.25], [0.8, 0.25], [0.8, -0.25]]) ropes.push(V3(x, 0.02, z), V3(0.15 + x * 0.3, 1.3, z * 0.8));
    boat.add(new THREE.LineSegments(new THREE.BufferGeometry().setFromPoints(ropes), rope));
    const prop = group(boat, -1.0, 0.08, 0);
    for (let i = 0; i < 3; i++) {
        const blade = m(new THREE.BoxGeometry(0.02, 0.3, 0.06), std('#c8963a', { m: 0.8, r: 0.3 }), 0, 0.15, 0, group(prop));
        blade.parent.rotation.x = (i / 3) * TAU;
    }
    const flag = m(planar([[0, 0], [0.3, -0.06], [0, -0.12]]), std('#3a8ad8', { side: THREE.DoubleSide }), 0.15, 1.3, 0, boat);
    ticks.push((t) => {
        boat.position.y = -0.35 + Math.sin(t * 1.2) * 0.1;
        boat.rotation.z = Math.sin(t * 0.9) * 0.05;
        prop.rotation.x = t * 14;
        flag.rotation.y = Math.sin(t * 5) * 0.3;
        const p = sailGeo.attributes.position;
        for (let i = 0; i < p.count; i++) {
            const x = sailBase[i * 3];
            p.setZ(i, Math.sin((x + 0.8) * 3.9) * 0.12 * (1 + Math.sin(t * 2) * 0.2));
        }
        p.needsUpdate = true;
        sailGeo.computeVertexNormals();
    });
    return { ticks, cam: [0, 0.55, 4.6], look: [0, 0.45, 0] };
}

function brassGull(scene, ctx) {
    const ticks = skyWorld(scene, ctx);
    const brass = std('#c8963a', { m: 0.9, r: 0.3 });
    const copper = std('#b8653a', { m: 0.85, r: 0.35 });
    const steel = std('#9aa0a8', { m: 0.9, r: 0.3 });
    const gull = group(scene, 0, 0.3, 0);
    gull.rotation.y = -0.6;
    m(cap(0.18, 0.5), brass, 0, 0, 0, gull).rotation.z = Math.PI / 2;
    m(sph(0.17), brass, 0.42, 0.12, 0, gull);
    m(cone(0.05, 0.25, 6), steel, 0.62, 0.1, 0, gull).rotation.z = -Math.PI / 2;
    for (const s of [-1, 1]) {
        m(tor(0.05, 0.015, 6, 16), copper, 0.5, 0.17, s * 0.12, gull).rotation.y = Math.PI / 2;
        m(sph(0.04, 8, 6), glow('#7ff6ff', 3), 0.5, 0.17, s * 0.12, gull);
    }
    const gear = group(gull, 0, 0, 0.19);
    m(tor(0.1, 0.025, 6, 16), copper, 0, 0, 0, gear);
    for (let i = 0; i < 8; i++) m(new THREE.BoxGeometry(0.04, 0.04, 0.03), copper, Math.cos(i * TAU / 8) * 0.13, Math.sin(i * TAU / 8) * 0.13, 0, gear);
    const wings = [];
    for (const s of [-1, 1]) {
        const pivot = group(gull, 0.05, 0.1, s * 0.15);
        for (let i = 0; i < 4; i++) {
            m(new THREE.BoxGeometry(0.5 - i * 0.08, 0.02, 0.24), i % 2 ? copper : brass, -i * 0.06, 0, s * (0.13 + i * 0.21), pivot);
        }
        wings.push([pivot, s]);
    }
    const prop = group(gull, -0.5, 0, 0);
    for (let i = 0; i < 3; i++) {
        const g = group(prop);
        g.rotation.x = (i / 3) * TAU;
        m(new THREE.BoxGeometry(0.02, 0.22, 0.05), steel, 0, 0.11, 0, g);
    }
    ticks.push(particles(scene, 20, { colour: '#9a9aa0', k: 0.8, size: 0.12, box: [1.2, 0.4, 0.4], centre: [-1.1, 0.3, 0.5], vel: [-0.6, 0.1, 0], wobble: 0.2, opacity: 0.4, seed: 4 }));
    ticks.push((t) => {
        wings.forEach(([p, s]) => { p.rotation.x = -s * Math.sin(t * 6) * 0.5; });
        prop.rotation.x = t * 18;
        gear.rotation.z = t * 2;
        gull.position.y = 0.3 + Math.sin(t * 6 + 1) * 0.05;
        gull.rotation.z = Math.sin(t * 0.8) * 0.08;
    });
    return { ticks, cam: [0, 0.45, 3.4], look: [0, 0.25, 0] };
}

function windmillGolem(scene, ctx) {
    const ticks = skyWorld(scene, ctx);
    const rock = std('#7a6a58', { flat: true, r: 0.9 });
    m(cone(1.0, 1.4, 7), rock, 0, -1.4, 0, scene).rotation.x = Math.PI;
    m(cyl(1.0, 1.0, 0.12, 7), std('#6aa84f', { flat: true }), 0, -0.68, 0, scene);
    const golem = group(scene, 0, -0.62, 0);
    const stone = std('#9a8f7f', { flat: true, r: 0.9 });
    for (const s of [-1, 1]) {
        m(new THREE.BoxGeometry(0.25, 0.5, 0.3), stone, s * 0.22, 0.25, 0, golem);
        const arm = m(new THREE.BoxGeometry(0.18, 0.6, 0.18), stone, s * 0.58, 0.85, 0, golem);
        arm.rotation.z = s * 0.25;
        m(ico(0.14, 0), stone, s * 0.66, 0.5, 0, golem);
        m(new THREE.BoxGeometry(0.1, 0.05, 0.02), glow('#ffc35a', 3), s * 0.12, 1.08, 0.37, golem);
    }
    m(cyl(0.35, 0.45, 0.85, 6), stone, 0, 0.85, 0, golem);
    m(new THREE.BoxGeometry(0.16, 0.24, 0.02), std('#5a3a20'), 0, 0.6, 0.41, golem);
    m(cone(0.42, 0.42, 6), std('#a84a3a', { flat: true }), 0, 1.47, 0, golem);
    m(cyl(0.05, 0.05, 0.2, 8), std('#5a4a3a'), 0, 1.3, 0.38, golem).rotation.x = Math.PI / 2;
    const blades = group(golem, 0, 1.3, 0.48);
    const sail = std('#f4ecd8', { r: 0.9, side: THREE.DoubleSide });
    for (let i = 0; i < 4; i++) {
        const g = group(blades);
        g.rotation.z = (i / 4) * TAU;
        m(new THREE.BoxGeometry(0.04, 1.0, 0.04), std('#5a4a3a'), 0, 0.5, 0, g);
        m(new THREE.BoxGeometry(0.22, 0.75, 0.01), sail, 0.12, 0.6, 0, g);
    }
    ticks.push((t) => {
        blades.rotation.z = -t * 2;
        golem.rotation.z = Math.sin(t * 1.4) * 0.03;
        golem.position.y = -0.62 + Math.abs(Math.sin(t * 1.4)) * 0.03;
    });
    return { ticks, cam: [0, 0.4, 4.6], look: [0, 0.35, 0] };
}

function aetherBalloonist(scene, ctx) {
    const ticks = skyWorld(scene, ctx);
    const rig = group(scene, 0, 0, 0);
    m(lathe([[0.001, -0.55], [0.25, -0.45], [0.6, 0], [0.72, 0.45], [0.6, 0.9], [0.3, 1.12], [0.001, 1.15]], 24),
        std('#ffffff', { map: stripeTexture('balloon', ['#e8783a', '#3ab8c8', '#f4ecd8'], 12), r: 0.7 }), 0, 0.6, 0, rig);
    const wicker = std('#9a6a3a', { r: 0.9 });
    m(cyl(0.24, 0.2, 0.28, 12), wicker, 0, -0.6, 0, rig);
    m(tor(0.24, 0.025, 6, 20), wicker, 0, -0.46, 0, rig).rotation.x = Math.PI / 2;
    const ropes = [];
    for (let i = 0; i < 4; i++) {
        const a = (i / 4) * TAU + 0.4;
        ropes.push(V3(Math.cos(a) * 0.22, -0.46, Math.sin(a) * 0.22), V3(Math.cos(a) * 0.22, 0.08, Math.sin(a) * 0.22));
    }
    rig.add(new THREE.LineSegments(new THREE.BufferGeometry().setFromPoints(ropes), new THREE.LineBasicMaterial({ color: '#4a3a2a' })));
    const burner = flame(rig, 0, -0.18, 0, 0.28, ['#3a6aff', '#ff8a1f', '#ffe08a']);
    const gnome = group(rig, 0.05, -0.32, 0.08);
    m(sph(0.09), std('#f0c8a0', { r: 0.7 }), 0, 0, 0, gnome);
    m(cone(0.09, 0.22, 10), std('#c83a3a'), 0, 0.13, -0.01, gnome).rotation.x = -0.25;
    m(cone(0.07, 0.15, 8), std('#f4f4f4'), 0, -0.1, 0.05, gnome).rotation.x = Math.PI;
    for (const s of [-1, 1]) m(tor(0.025, 0.008, 6, 12), std('#b8653a', { m: 0.8, r: 0.3 }), s * 0.035, 0.02, 0.08, gnome);
    const arm = m(cap(0.025, 0.14), std('#3a5a8a'), 0.1, 0.02, 0.02, gnome);
    for (const s of [-1, 1]) m(sph(0.05, 8, 6), std('#8a6a4a'), s * 0.26, -0.68, 0.1, rig);
    ticks.push((t) => {
        rig.position.y = Math.sin(t * 0.9) * 0.1;
        rig.rotation.z = Math.sin(t * 0.7) * 0.04;
        burner(t);
        arm.rotation.z = -1.2 + Math.sin(t * 6) * 0.4;
    });
    return { ticks, cam: [0, 0.3, 4.6], look: [0, 0.3, 0] };
}

function skyforgeDreadnought(scene, ctx) {
    const ticks = skyWorld(scene, ctx);
    const ship = group(scene, 0, 0.35, 0);
    ship.rotation.y = -0.5;
    const hull = std('#8a7a6a', { m: 0.6, r: 0.4 });
    const brass = std('#c8963a', { m: 0.9, r: 0.3 });
    m(sph(0.7, 32, 16), hull, 0, 0, 0, ship).scale.set(2.2, 0.75, 0.75);
    for (let x = -1.2; x <= 1.21; x += 0.4) {
        const r = 0.7 * 0.75 * Math.sqrt(Math.max(0.05, 1 - (x / 1.54) ** 2)) + 0.01;
        m(tor(r, 0.02, 6, 32), brass, x, 0, 0, ship).rotation.y = Math.PI / 2;
    }
    const finMat = std('#b8653a', { m: 0.8, r: 0.35, side: THREE.DoubleSide });
    m(planar([[0, 0], [-0.5, 0.55], [-0.6, 0.55], [-0.45, 0]]), finMat, -1.3, 0.1, 0, ship);
    m(planar([[0, 0], [-0.5, 0.55], [-0.6, 0.55], [-0.45, 0]], (u, v) => [u, 0, v]), finMat, -1.3, 0, 0.05, ship);
    m(planar([[0, 0], [-0.5, 0.55], [-0.6, 0.55], [-0.45, 0]], (u, v) => [u, 0, -v]), finMat, -1.3, 0, -0.05, ship);
    m(new THREE.BoxGeometry(1.4, 0.28, 0.36), std('#4a3a2c', { r: 0.7 }), 0, -0.68, 0, ship);
    for (let i = 0; i < 6; i++) m(new THREE.BoxGeometry(0.1, 0.08, 0.01), glow('#ffd27a', 2.5), -0.55 + i * 0.22, -0.66, 0.185, ship);
    for (const x of [-0.5, 0.5]) m(cyl(0.02, 0.02, 0.3, 6), brass, x, -0.42, 0, ship);
    const props = [];
    for (const s of [-1, 1]) {
        m(cyl(0.12, 0.1, 0.42, 12), brass, -0.3, -0.45, s * 0.52, ship).rotation.z = Math.PI / 2;
        const prop = group(ship, -0.53, -0.45, s * 0.52);
        for (let i = 0; i < 4; i++) {
            const g = group(prop);
            g.rotation.x = (i / 4) * TAU;
            m(new THREE.BoxGeometry(0.02, 0.28, 0.06), std('#d8d8e0', { m: 1, r: 0.2 }), 0, 0.14, 0, g);
        }
        props.push(prop);
        m(cyl(0.04, 0.05, 0.3, 8), std('#3a3a40', { m: 0.8 }), 0.4, -0.72, s * 0.2, ship).rotation.z = Math.PI / 2;
    }
    const flag = m(new THREE.PlaneGeometry(0.4, 0.22, 6, 1).translate(-0.2, 0, 0), std('#c83a3a', { side: THREE.DoubleSide }), -1.85, 0.4, 0, ship);
    const flagBase = flag.geometry.attributes.position.array.slice();
    ticks.push(particles(scene, 30, { colour: '#c8c8c8', k: 0.7, size: 0.15, box: [1.5, 0.5, 0.5], centre: [-1.4, -0.2, 0.6], vel: [-0.5, 0.15, 0], wobble: 0.2, opacity: 0.35, seed: 6 }));
    ticks.push((t) => {
        props.forEach((p) => { p.rotation.x = t * 16; });
        ship.position.y = 0.35 + Math.sin(t * 0.8) * 0.08;
        ship.rotation.z = Math.sin(t * 0.6) * 0.03;
        const p = flag.geometry.attributes.position;
        for (let i = 0; i < p.count; i++) p.setZ(i, Math.sin(flagBase[i * 3] * 12 + t * 8) * 0.04 * -flagBase[i * 3] * 3);
        p.needsUpdate = true;
    });
    return { ticks, cam: [0, 0.3, 4.8], look: [0, 0.05, 0] };
}

function tempestRoc(scene, ctx) {
    const ticks = skyWorld(scene, ctx, { storm: true });
    const rim = new THREE.PointLight('#9fe8ff', 12, 6, 1.4);
    rim.position.set(0.5, 1.2, 1.6);
    scene.add(rim);
    const roc = group(scene, 0, 0.35, 0);
    const plumage = std('#3a4a5a', { r: 0.7 });
    m(sph(0.35), plumage, 0, 0, 0, roc).scale.set(0.85, 1.15, 0.8);
    m(sph(0.28), std('#8aa0b8', { r: 0.8 }), 0, -0.05, 0.15, roc).scale.set(0.9, 1.1, 0.6);
    m(sph(0.22), plumage, 0, 0.5, 0.06, roc);
    m(cone(0.07, 0.22, 6), std('#e8c040', { r: 0.4 }), 0, 0.44, 0.28, roc).rotation.x = Math.PI / 2 + 0.5;
    for (const s of [-1, 1]) m(sph(0.035, 8, 6), glow('#7ff6ff', 6), s * 0.09, 0.55, 0.2, roc);
    for (let i = 0; i < 4; i++) m(cone(0.035, 0.3, 5), std('#5a6a82'), (i - 1.5) * 0.06, 0.72, -0.05, roc).rotation.z = (i - 1.5) * -0.35;
    const featherGeo = cone(0.2, 1.2, 6).translate(0, 0.6, 0).scale(1, 1, 0.2);
    const edge = glow('#9fe8ff', 1.6, { add: true, o: 0.45 });
    const wings = [];
    for (const s of [-1, 1]) {
        const pivot = group(roc, s * 0.25, 0.2, -0.05);
        for (let i = 0; i < 9; i++) {
            const a = 0.25 + i * 0.13;
            const f = m(featherGeo, std(new THREE.Color('#4a5a72').lerp(new THREE.Color('#a8b8d0'), i / 9), { r: 0.7 }), 0, 0, 0, pivot);
            f.scale.set(1, 0.8 + i * 0.07, 1);
            f.rotation.z = -s * (Math.PI / 2 - a);
            if (i % 2 === 0) {
                const e = m(featherGeo, edge, 0, 0, 0, pivot);
                e.scale.set(0.12, 0.84 + i * 0.07, 1.4);
                e.rotation.z = f.rotation.z;
            }
        }
        wings.push([pivot, s]);
    }
    for (let i = 0; i < 5; i++) {
        const tail = m(featherGeo, plumage, (i - 2) * 0.07, -0.35, -0.1, roc);
        tail.rotation.z = Math.PI + (i - 2) * 0.2;
        tail.scale.y = 0.6;
    }
    ticks.push((t) => {
        wings.forEach(([p, s]) => { p.rotation.z = s * Math.sin(t * 2.6) * 0.45; p.rotation.y = s * Math.sin(t * 2.6 + 1) * 0.15; });
        roc.position.y = 0.35 + Math.sin(t * 2.6 + 1.4) * 0.12;
    });
    return { ticks, cam: [0, 0.4, 4.6], look: [0, 0.35, 0] };
}

/** Zephyra, shared by her regular and secret printings: a whale built as a chain of spheres. */
function whale(parent, { glowing = false } = {}) {
    const back = std('#4a6a9a', { r: 0.5, e: glowing ? '#2a5aff' : '#000000', ei: glowing ? 0.35 : 1 });
    const belly = std('#d8e4f0', { r: 0.6 });
    const chain = [];
    const n = 22;
    for (let i = 0; i < n; i++) {
        const u = i / (n - 1);
        const r = 0.08 + 0.48 * Math.pow(Math.sin(Math.PI * Math.min(1, 0.32 + u * 0.8)), 0.8);
        const s = m(sph(r, 16, 12), back, 0, 0, 0, parent);
        const b = m(sph(r * 0.85, 14, 10), belly, 0, -r * 0.3, r * 0.08, s);
        void b;
        if (glowing && i % 3 === 0) m(sph(r * 0.12, 6, 4), glow('#9fe8ff', 4), 0, r * 0.75, r * 0.5, s);
        chain.push([s, u, r]);
    }
    const head = chain[0][0];
    for (const z of [-1, 1]) {
        m(sph(0.05, 8, 6), std('#0a0a14', { r: 0.1 }), 0.25, 0.05, z * 0.4, head);
        m(sph(0.02, 6, 4), glow('#ffffff', 3), 0.27, 0.07, z * 0.43, head);
    }
    const finGeo = planar([[0, 0], [-0.2, 0.15], [-0.75, 0.05], [-0.5, -0.1]], (u, v) => [u, 0, v]);
    const fins = [];
    for (const z of [-1, 1]) {
        const pivot = group(chain[5][0], 0, -0.15, z * 0.42);
        const f = m(finGeo, std('#5a7aa8', { side: THREE.DoubleSide, r: 0.5 }), 0, 0, 0, pivot);
        f.scale.z = z;
        fins.push([pivot, z]);
    }
    const flukes = group(chain[n - 1][0], -0.05, 0, 0);
    m(planar([[0, 0], [-0.4, 0.5], [-0.25, 0.1], [-0.45, 0], [-0.25, -0.1], [-0.4, -0.5]], (u, v) => [u, 0, v]), std('#4a6a9a', { side: THREE.DoubleSide, r: 0.5 }), 0, 0, 0, flukes);
    if (!glowing) {
        const isle = group(chain[8][0], 0, 0.45, 0);
        m(sph(0.35, 14, 8), std('#6aa84f', { flat: true }), 0, 0, 0, isle).scale.set(1.4, 0.35, 1);
        for (let k = 0; k < 3; k++) m(cone(0.07, 0.25, 6), std('#2f6a3a', { flat: true }), -0.3 + k * 0.2, 0.18, (k % 2) * 0.12, isle);
        m(new THREE.BoxGeometry(0.12, 0.1, 0.1), std('#e8dcc8'), 0.25, 0.12, -0.05, isle);
        m(cone(0.1, 0.1, 4), std('#a84a3a'), 0.25, 0.22, -0.05, isle).rotation.y = Math.PI / 4;
        m(sph(0.02, 6, 4), glow('#ffd27a', 3), 0.31, 0.12, 0.0, isle);
    }
    return (t) => {
        for (const [s, u] of chain) {
            s.position.set(1.4 - u * 3.0, Math.sin(t * 1.2 - u * 3) * 0.12 * u, Math.sin(t * 0.8 - u * 2) * 0.05 * u);
        }
        fins.forEach(([p, z]) => { p.rotation.x = z * Math.sin(t * 1.2) * 0.35; });
        flukes.rotation.z = Math.sin(t * 1.2 - 3) * 0.4;
    };
}

function zephyra(scene, ctx) {
    const ticks = skyWorld(scene, ctx);
    const w = group(scene, 0.1, 0.15, 0);
    w.rotation.y = -0.35;
    ticks.push(whale(w));
    ticks.push(particles(scene, 14, { colour: '#2a3040', k: 1, size: 0.08, box: [5, 2, 2], centre: [0, 1.2, -1], vel: [0.6, 0, 0], wobble: 0.6, opacity: 1, seed: 11 }));
    ticks.push((t) => { w.position.y = 0.15 + Math.sin(t * 0.6) * 0.1; });
    return { ticks, cam: [0, 0.45, 5.0], look: [0, 0.15, 0] };
}

function zephyraStormborn(scene, ctx) {
    const ticks = skyWorld(scene, ctx, { storm: true, islands: false });
    const rays = raysPlane(scene, '#7fd8ff', 0, 0.6, -2.5, 7, 0.45);
    ticks.push((t) => { rays.rotation.z = -t * 0.15; });
    const aurora = [];
    ['#5affb0', '#c87aff', '#5ad8ff'].forEach((col, i) => {
        const geo = new THREE.PlaneGeometry(9, 0.9, 40, 1);
        const base = geo.attributes.position.array.slice();
        m(geo, glow(col, 1.6, { add: true, o: 0.35, side: THREE.DoubleSide }), 0, 2.1 + i * 0.35, -4 - i * 0.4, scene);
        aurora.push([geo, base, i]);
    });
    ticks.push((t) => {
        aurora.forEach(([geo, base, i]) => {
            const p = geo.attributes.position;
            for (let k = 0; k < p.count; k++) p.setY(k, base[k * 3 + 1] + Math.sin(base[k * 3] * 0.7 + t * (0.6 + i * 0.2)) * 0.35);
            p.needsUpdate = true;
        });
    });
    const w = group(scene, 0.1, 0.3, 0.4);
    w.rotation.set(0, -0.3, 0.2);
    w.scale.setScalar(0.85);
    ticks.push(whale(w, { glowing: true }));
    ticks.push(vortex(scene, 200, '#9fe8ff'));
    return { ticks, cam: [0, 0.3, 6.2], look: [0, 0.4, 0], fov: 48 };
}

function unknown(scene) {
    skyDome(scene, '#222', '#555', '#111');
    const q = m(new THREE.TorusKnotGeometry(0.6, 0.18, 80, 10), std('#888', { m: 0.6, r: 0.3 }), 0, 0, 0, scene);
    scene.add(new THREE.HemisphereLight('#fff', '#222', 2));
    return { ticks: [(t) => { q.rotation.set(t, t * 0.7, 0); }], cam: [0, 0, 4], look: [0, 0, 0] };
}

const DESIGNS = {
    'lantern-moth': lanternMoth,
    'mossback-toad': mossbackToad,
    'cap-sprout': capSprout,
    'wisp-fox': wispFox,
    'hollow-stag': hollowStag,
    'thornweaver': thornweaver,
    'rootmother': rootmother,
    'fungal-bellringer': fungalBellringer,
    'morrowgaze': morrowgaze,
    'morrowgaze-moonbound': morrowgazeMoonbound,
    'gloomwood-lantern': gloomwoodLantern,
    'gale-kite': galeKite,
    'cloud-ram': cloudRam,
    'sky-skiff': skySkiff,
    'brass-gull': brassGull,
    'windmill-golem': windmillGolem,
    'aether-balloonist': aetherBalloonist,
    'skyforge-dreadnought': skyforgeDreadnought,
    'tempest-roc': tempestRoc,
    'zephyra': zephyra,
    'zephyra-stormborn': zephyraStormborn,
};

/**
 * Builds the art scene for a card face.
 * @returns {{ scene, camera, tick(dt), parallax(x, y), dispose() }}
 */
export function createArt(face, aspect) {
    const scene = new THREE.Scene();
    const ctx = { seed: hashString(face.art) % 1000, setId: face.setId };
    const build = DESIGNS[face.art] ?? unknown;
    const spec = build(scene, ctx);
    const camera = new THREE.PerspectiveCamera(spec.fov ?? 38, aspect, 0.1, 120);
    const base = new THREE.Vector3(...spec.cam);
    const look = new THREE.Vector3(...spec.look);
    camera.position.copy(base);
    camera.lookAt(look);
    const right = new THREE.Vector3().setFromMatrixColumn(camera.matrixWorld, 0);
    const up = new THREE.Vector3().setFromMatrixColumn(camera.matrixWorld, 1);
    let t = Math.random() * 20;
    return {
        scene,
        camera,
        tick(dt) {
            t += dt;
            for (const fn of spec.ticks) fn(t, dt);
        },
        /** Shifts the camera inside the card as the card tilts: x, y roughly in [-1, 1]. */
        parallax(x, y) {
            camera.position.copy(base).addScaledVector(right, x * 0.9).addScaledVector(up, y * 0.6);
            camera.lookAt(look);
        },
        dispose() {
            scene.traverse((o) => {
                if (o.geometry) o.geometry.dispose();
                if (o.material) {
                    const mats = Array.isArray(o.material) ? o.material : [o.material];
                    mats.forEach((mm) => {
                        if (mm.map && !mm.map.userData?.shared && mm.map !== softDotTexture() && mm.map !== raysTexture()) mm.map.dispose();
                        mm.dispose();
                    });
                }
            });
        },
    };
}
