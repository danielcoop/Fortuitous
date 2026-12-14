// Shared bits: palettes, easing, a tiny tween scheduler, and canvas helpers.
import * as THREE from 'three';

export const CARD_W = 2.5;
export const CARD_H = 3.5;
export const CARD_T = 0.016;

export const RARITY_COLOURS = {
    common: '#c9c1b4',
    uncommon: '#6fd6ff',
    rare: '#ffc94a',
    mythic: '#ff5ad1',
    secret: '#ff4040',
    promo: '#6cf0a0',
};

/** Colour by presentation rank (0 common … 4 secret). */
export const RANK_COLOURS = ['#c9c1b4', '#6fd6ff', '#ffc94a', '#ff5ad1', '#ff4040'];

export const SETS = {
    gloomwood: {
        name: 'Gloomwood',
        frame: '#1a1426', frameHi: '#3a2a52', accent: '#9b7bff', glow: '#c8ff7a',
        dark: '#0a0712', light: '#ece2ff', ink: '#22182e', parchment: '#e6e0d0',
        matA: '#0b0814', matB: '#1e1430',
    },
    skyreach: {
        name: 'Skyreach',
        frame: '#1b3550', frameHi: '#3d6a92', accent: '#ffc35a', glow: '#ffe9a8',
        dark: '#0c1a2a', light: '#f2f8ff', ink: '#1a2636', parchment: '#f4ecd8',
        matA: '#0d1b2c', matB: '#1d3a5a',
    },
};

export const palette = (setId) => SETS[setId] ?? SETS.gloomwood;

// ---------------------------------------------------------------------------------------------
// Easing and tweens

export const ease = {
    linear: (k) => k,
    inOut: (k) => k * k * (3 - 2 * k),
    out: (k) => 1 - Math.pow(1 - k, 3),
    in: (k) => k * k * k,
    back: (k) => { const s = 1.70158; k -= 1; return k * k * ((s + 1) * k + s) + 1; },
    elastic: (k) => k === 0 || k === 1 ? k : Math.pow(2, -10 * k) * Math.sin((k * 10 - 0.75) * (2 * Math.PI / 3)) + 1,
};

export class Tweens {
    constructor() { this.items = []; }

    /** Runs fn(k) for k from 0 to 1 over seconds; resolves when done, or early if fn returns true. */
    to(seconds, fn, easing = ease.inOut) {
        return new Promise((resolve) => {
            this.items.push({ t: 0, d: Math.max(0.0001, seconds), fn, easing, resolve });
        });
    }

    wait(seconds) { return this.to(seconds, () => { }); }

    update(dt) {
        for (let i = this.items.length - 1; i >= 0; i--) {
            const it = this.items[i];
            it.t += dt;
            const k = Math.min(1, it.t / it.d);
            const stop = it.fn(it.easing(k), k) === true;
            if (k >= 1 || stop) { this.items.splice(i, 1); it.resolve(); }
        }
    }

    clear() { this.items.forEach((it) => it.resolve()); this.items = []; }
}

// ---------------------------------------------------------------------------------------------
// Geometry

export function roundedRectShape(w, h, r) {
    const s = new THREE.Shape();
    const x = -w / 2, y = -h / 2;
    s.moveTo(x + r, y);
    s.lineTo(x + w - r, y);
    s.quadraticCurveTo(x + w, y, x + w, y + r);
    s.lineTo(x + w, y + h - r);
    s.quadraticCurveTo(x + w, y + h, x + w - r, y + h);
    s.lineTo(x + r, y + h);
    s.quadraticCurveTo(x, y + h, x, y + h - r);
    s.lineTo(x, y + r);
    s.quadraticCurveTo(x, y, x + r, y);
    return s;
}

/** A flat rounded rectangle whose UVs run 0..1 across its bounds. */
export function roundedRectGeometry(w, h, r, segments = 6) {
    const geo = new THREE.ShapeGeometry(roundedRectShape(w, h, r), segments);
    const pos = geo.attributes.position;
    const uv = geo.attributes.uv;
    for (let i = 0; i < pos.count; i++) {
        uv.setXY(i, pos.getX(i) / w + 0.5, pos.getY(i) / h + 0.5);
    }
    return geo;
}

// ---------------------------------------------------------------------------------------------
// Canvas helpers

export function canvas(w, h) {
    const c = document.createElement('canvas');
    c.width = w; c.height = h;
    return [c, c.getContext('2d')];
}

export function canvasTexture(c) {
    const t = new THREE.CanvasTexture(c);
    t.colorSpace = THREE.SRGBColorSpace;
    t.anisotropy = 8;
    return t;
}

export function roundRect(ctx, x, y, w, h, r) {
    ctx.beginPath();
    ctx.moveTo(x + r, y);
    ctx.arcTo(x + w, y, x + w, y + h, r);
    ctx.arcTo(x + w, y + h, x, y + h, r);
    ctx.arcTo(x, y + h, x, y, r);
    ctx.arcTo(x, y, x + w, y, r);
    ctx.closePath();
}

export function wrapText(ctx, text, x, y, maxWidth, lineHeight) {
    const words = text.split(' ');
    let line = '';
    for (const word of words) {
        const test = line ? `${line} ${word}` : word;
        if (ctx.measureText(test).width > maxWidth && line) {
            ctx.fillText(line, x, y);
            line = word;
            y += lineHeight;
        } else {
            line = test;
        }
    }
    if (line) ctx.fillText(line, x, y);
    return y;
}

/** Deterministic noise speckle, so a frame has texture without an image file. */
export function speckle(ctx, w, h, count, alpha, seed = 1) {
    let s = seed;
    const rnd = () => (s = (s * 16807) % 2147483647) / 2147483647;
    for (let i = 0; i < count; i++) {
        ctx.fillStyle = rnd() > 0.5 ? `rgba(255,255,255,${alpha * rnd()})` : `rgba(0,0,0,${alpha * rnd()})`;
        ctx.fillRect(rnd() * w, rnd() * h, 1 + rnd() * 2, 1 + rnd() * 2);
    }
}

let softDot;
/** A soft round sprite for particles and glows. */
export function softDotTexture() {
    if (softDot) return softDot;
    const [c, ctx] = canvas(64, 64);
    const g = ctx.createRadialGradient(32, 32, 0, 32, 32, 32);
    g.addColorStop(0, 'rgba(255,255,255,1)');
    g.addColorStop(0.25, 'rgba(255,255,255,0.8)');
    g.addColorStop(1, 'rgba(255,255,255,0)');
    ctx.fillStyle = g;
    ctx.fillRect(0, 0, 64, 64);
    softDot = new THREE.CanvasTexture(c);
    return softDot;
}

let raysTex;
/** God-rays fan for big reveals. */
export function raysTexture() {
    if (raysTex) return raysTex;
    const [c, ctx] = canvas(512, 512);
    ctx.translate(256, 256);
    const n = 18;
    for (let i = 0; i < n; i++) {
        ctx.rotate((Math.PI * 2) / n);
        const g = ctx.createLinearGradient(0, 0, 0, 256);
        g.addColorStop(0, 'rgba(255,255,255,0.9)');
        g.addColorStop(1, 'rgba(255,255,255,0)');
        ctx.fillStyle = g;
        ctx.beginPath();
        ctx.moveTo(0, 0);
        ctx.lineTo(-18 - (i % 3) * 8, 256);
        ctx.lineTo(18 + (i % 3) * 8, 256);
        ctx.closePath();
        ctx.fill();
    }
    raysTex = new THREE.CanvasTexture(c);
    return raysTex;
}

/** A camera-facing text label, e.g. "NEW!" over a fresh pull. */
export function textSprite(text, colour, { size = 0.55, font = 'bold 84px Georgia, serif' } = {}) {
    const [c, ctx] = canvas(512, 128);
    ctx.font = font;
    ctx.textAlign = 'center';
    ctx.textBaseline = 'middle';
    ctx.lineWidth = 10;
    ctx.strokeStyle = 'rgba(0,0,0,0.75)';
    ctx.strokeText(text, 256, 64);
    ctx.fillStyle = colour;
    ctx.fillText(text, 256, 64);
    const tex = canvasTexture(c);
    const mat = new THREE.SpriteMaterial({ map: tex, transparent: true, depthWrite: false, depthTest: false });
    const sprite = new THREE.Sprite(mat);
    sprite.scale.set(size * 4, size, 1);
    sprite.renderOrder = 20;
    return sprite;
}

export function disposeTree(root) {
    root.traverse((o) => {
        if (o.geometry) o.geometry.dispose();
        if (o.material) {
            const mats = Array.isArray(o.material) ? o.material : [o.material];
            for (const m of mats) {
                for (const key of ['map', 'emissiveMap', 'alphaMap']) {
                    if (m[key] && m[key] !== softDot && m[key] !== raysTex && !m[key].userData?.shared) m[key].dispose();
                }
                m.dispose();
            }
        }
    });
}

export const rand = (a, b) => a + Math.random() * (b - a);
export const clamp = (v, a, b) => Math.max(a, Math.min(b, v));
export const lerp = (a, b, k) => a + (b - a) * k;
export const damp = (a, b, lambda, dt) => lerp(a, b, 1 - Math.exp(-lambda * dt));
