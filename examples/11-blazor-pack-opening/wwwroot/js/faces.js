// Everything 2D that ends up on a 3D surface: card faces and backs, the pack wrapper, the
// playmat — all drawn to canvases at runtime, so the example ships no image files.
import * as THREE from 'three';
import {
    canvas, canvasTexture, roundRect, wrapText, speckle, palette, RARITY_COLOURS, SETS,
} from './kit.js';

export const FACE_PX_W = 640;
export const FACE_PX_H = 896;
const PX = 256; // canvas pixels per world unit

/** The art window of a regular card, in card-local world units. */
export const ART_WINDOW = { x: 0, y: (448 - 328) / PX, w: 544 / PX, h: 408 / PX, aspect: 544 / 408 };
/** The art window of a full-art (secret) card. */
export const FULL_ART_WINDOW = { x: 0, y: 0, w: 592 / PX, h: 848 / PX, aspect: 592 / 848 };

export const isFullArt = (face) => face.rank >= 4 || face.variant === 'secret-art';

const RARITY_LETTER = { common: 'C', uncommon: 'U', rare: 'R', mythic: 'M', secret: 'S', promo: 'P' };

// ---------------------------------------------------------------------------------------------
// Set emblems, in unit coordinates centred on (0,0)

export function emblemPath(ctx, setId, x, y, size) {
    ctx.save();
    ctx.translate(x, y);
    ctx.scale(size, size);
    ctx.beginPath();
    if (setId === 'skyreach') {
        // A feather.
        ctx.moveTo(0.05, -1);
        ctx.bezierCurveTo(0.75, -0.6, 0.7, 0.35, 0.1, 0.75);
        ctx.lineTo(0.05, 1);
        ctx.lineTo(-0.05, 1);
        ctx.lineTo(-0.08, 0.72);
        ctx.bezierCurveTo(-0.65, 0.3, -0.55, -0.55, 0.05, -1);
        ctx.closePath();
        for (const y of [-0.5, -0.15, 0.2]) {
            ctx.moveTo(0.02, y + 0.06);
            ctx.lineTo(0.5, y - 0.12);
            ctx.lineTo(0.5, y - 0.05);
            ctx.lineTo(0.02, y + 0.13);
            ctx.closePath();
        }
    } else {
        // A crescent moon with a mushroom cut out of it: the outer circle's long arc, then
        // back along the inner circle, each going the way that avoids the bite.
        const cx = 0.42, cy = -0.18, r = 0.78;
        const d = Math.hypot(cx, cy), along = (1 - r * r + d * d) / (2 * d), h = Math.sqrt(1 - along * along);
        const ux = cx / d, uy = cy / d;
        const p1 = [ux * along - uy * h, uy * along + ux * h];
        const p2 = [ux * along + uy * h, uy * along - ux * h];
        const TWO_PI = Math.PI * 2;
        const bite = Math.atan2(cy, cx);
        const arcAvoiding = (x, y, rad, from, to) => {
            const a1 = Math.atan2(from[1] - y, from[0] - x), a2 = Math.atan2(to[1] - y, to[0] - x);
            const wrap = (v) => ((v % TWO_PI) + TWO_PI) % TWO_PI;
            ctx.arc(x, y, rad, a1, a2, wrap(bite - a1) < wrap(a2 - a1));
        };
        ctx.moveTo(...p1);
        arcAvoiding(0, 0, 1, p1, p2);
        arcAvoiding(cx, cy, r, p2, p1);
        ctx.closePath();
        ctx.moveTo(-0.92, 0.05);
        ctx.bezierCurveTo(-0.92, -0.32, -0.44, -0.32, -0.44, 0.05);
        ctx.closePath();
        ctx.rect(-0.73, 0.05, 0.1, 0.28);
    }
    ctx.restore();
}

function drawEmblem(ctx, setId, x, y, size, fill, stroke) {
    emblemPath(ctx, setId, x, y, size);
    ctx.fillStyle = fill;
    ctx.fill('evenodd');
    if (stroke) {
        ctx.lineWidth = 2;
        ctx.strokeStyle = stroke;
        ctx.stroke();
    }
}

function gem(ctx, x, y, r, colour) {
    const g = ctx.createRadialGradient(x - r * 0.35, y - r * 0.35, 1, x, y, r);
    g.addColorStop(0, '#ffffff');
    g.addColorStop(0.35, colour);
    g.addColorStop(1, '#000000');
    ctx.beginPath();
    ctx.moveTo(x, y - r);
    ctx.lineTo(x + r, y);
    ctx.lineTo(x, y + r);
    ctx.lineTo(x - r, y);
    ctx.closePath();
    ctx.fillStyle = g;
    ctx.fill();
    ctx.lineWidth = 2;
    ctx.strokeStyle = 'rgba(0,0,0,0.7)';
    ctx.stroke();
}

function parchment(ctx, x, y, w, h, r, p, light = 0) {
    const g = ctx.createLinearGradient(0, y, 0, y + h);
    g.addColorStop(0, p.parchment);
    g.addColorStop(1, shade(p.parchment, -0.12 + light));
    roundRect(ctx, x, y, w, h, r);
    ctx.fillStyle = g;
    ctx.fill();
    ctx.lineWidth = 3;
    ctx.strokeStyle = 'rgba(0,0,0,0.55)';
    ctx.stroke();
}

function shade(hex, amount) {
    const c = new THREE.Color(hex);
    const hsl = {};
    c.getHSL(hsl);
    c.setHSL(hsl.h, hsl.s, Math.max(0, Math.min(1, hsl.l + amount)));
    return `#${c.getHexString()}`;
}

function fitFont(ctx, text, weight, family, size, maxWidth) {
    do {
        ctx.font = `${weight} ${size}px ${family}`;
        size -= 1;
    } while (ctx.measureText(text).width > maxWidth && size > 14);
}

const SERIF = 'Georgia, "Palatino Linotype", serif';
const SANS = '"Segoe UI", system-ui, sans-serif';

// ---------------------------------------------------------------------------------------------
// Card faces

/** The printed frame of a regular card. The art window is left black: the 3D art sits on it. */
export function drawCardFace(face) {
    const [c, ctx] = canvas(FACE_PX_W, FACE_PX_H);
    const p = palette(face.setId);
    const rarityColour = RARITY_COLOURS[face.rarity] ?? '#ffffff';

    // Outer border and frame.
    roundRect(ctx, 0, 0, FACE_PX_W, FACE_PX_H, 34);
    ctx.fillStyle = '#0a0a0c';
    ctx.fill();

    const frame = ctx.createLinearGradient(0, 0, FACE_PX_W, FACE_PX_H);
    frame.addColorStop(0, p.frameHi);
    frame.addColorStop(0.5, p.frame);
    frame.addColorStop(1, p.frameHi);
    roundRect(ctx, 14, 14, FACE_PX_W - 28, FACE_PX_H - 28, 24);
    ctx.fillStyle = frame;
    ctx.fill();
    speckle(ctx, FACE_PX_W, FACE_PX_H, 3500, 0.18, face.id.length * 97 + 13);

    // Faint emblem watermark across the frame.
    ctx.globalAlpha = 0.08;
    drawEmblem(ctx, face.setId, FACE_PX_W / 2, FACE_PX_H * 0.55, 260, p.light);
    ctx.globalAlpha = 1;

    ctx.lineWidth = 3;
    ctx.strokeStyle = face.rank >= 2 ? rarityColour : p.accent;
    ctx.globalAlpha = 0.65;
    roundRect(ctx, 22, 22, FACE_PX_W - 44, FACE_PX_H - 44, 20);
    ctx.stroke();
    ctx.globalAlpha = 1;

    // Name plate.
    parchment(ctx, 36, 36, 568, 76, 14, p);
    ctx.fillStyle = p.ink;
    ctx.textBaseline = 'middle';
    ctx.textAlign = 'left';
    fitFont(ctx, face.name, 'bold', SERIF, 38, 470);
    ctx.fillText(face.name, 58, 76);
    gem(ctx, 572, 74, 18, rarityColour);

    // Art window (the 3D art covers this).
    roundRect(ctx, 42, 118, 556, 420, 10);
    ctx.fillStyle = '#000';
    ctx.fill();
    ctx.lineWidth = 4;
    ctx.strokeStyle = face.rank >= 2 ? rarityColour : shade(p.accent, -0.15);
    ctx.stroke();

    // Type line.
    parchment(ctx, 36, 552, 568, 54, 12, p);
    ctx.fillStyle = p.ink;
    fitFont(ctx, face.typeLine, 'bold', SERIF, 26, 470);
    ctx.fillText(face.typeLine, 56, 580);
    drawEmblem(ctx, face.setId, 572, 579, 17, rarityColour, 'rgba(0,0,0,0.8)');

    // Text box.
    parchment(ctx, 48, 618, 544, 206, 12, p, 0.06);
    ctx.globalAlpha = 0.1;
    drawEmblem(ctx, face.setId, 320, 720, 80, p.ink);
    ctx.globalAlpha = 1;
    ctx.fillStyle = p.ink;
    ctx.font = `italic 28px ${SERIF}`;
    ctx.textBaseline = 'alphabetic';
    wrapText(ctx, face.flavour, 74, 676, 492, 38);

    // Footer.
    footer(ctx, face, p.light);
    return c;
}

function footer(ctx, face, colour) {
    ctx.fillStyle = colour;
    ctx.globalAlpha = 0.85;
    ctx.font = `600 19px ${SANS}`;
    ctx.textBaseline = 'middle';
    ctx.textAlign = 'left';
    const variant = face.variant ? ` · ${face.variant === 'foil' ? '★ FOIL' : face.variant.toUpperCase()}` : '';
    ctx.fillText(`${face.number} · ${RARITY_LETTER[face.rarity] ?? '?'}${variant}`, 44, 852);
    ctx.textAlign = 'center';
    ctx.fillText(face.setName.toUpperCase(), 320, 852);
    ctx.textAlign = 'right';
    ctx.fillText('◆ FORTUITOUS', 596, 852);
    ctx.globalAlpha = 1;
    ctx.textAlign = 'left';
}

/** A full-art card's border; the art fills the inside. */
export function drawFullArtBase(face) {
    const [c, ctx] = canvas(FACE_PX_W, FACE_PX_H);
    roundRect(ctx, 0, 0, FACE_PX_W, FACE_PX_H, 34);
    const g = ctx.createConicGradient
        ? ctx.createConicGradient(0, FACE_PX_W / 2, FACE_PX_H / 2)
        : ctx.createLinearGradient(0, 0, FACE_PX_W, FACE_PX_H);
    ['#ff4d4d', '#ffb84d', '#fff35c', '#5cff8a', '#4dd2ff', '#9b5cff', '#ff4dd2', '#ff4d4d']
        .forEach((col, i, all) => g.addColorStop(i / (all.length - 1), col));
    ctx.fillStyle = g;
    ctx.fill();
    roundRect(ctx, 20, 20, FACE_PX_W - 40, FACE_PX_H - 40, 18);
    ctx.fillStyle = '#000';
    ctx.fill();
    return c;
}

/** A full-art card's text, on glass over the art. */
export function drawFullArtOverlay(face) {
    const [c, ctx] = canvas(FACE_PX_W, FACE_PX_H);
    const p = palette(face.setId);
    const gold = '#ffe7a6';

    const top = ctx.createLinearGradient(0, 24, 0, 130);
    top.addColorStop(0, 'rgba(0,0,0,0.72)');
    top.addColorStop(1, 'rgba(0,0,0,0)');
    ctx.fillStyle = top;
    ctx.fillRect(24, 24, 592, 120);

    ctx.fillStyle = gold;
    ctx.textBaseline = 'middle';
    fitFont(ctx, face.name, 'bold', SERIF, 40, 480);
    ctx.shadowColor = 'rgba(0,0,0,0.9)';
    ctx.shadowBlur = 8;
    ctx.fillText(face.name, 52, 74);
    ctx.shadowBlur = 0;
    gem(ctx, 576, 74, 18, RARITY_COLOURS.secret);

    roundRect(ctx, 40, 640, 560, 190, 16);
    ctx.fillStyle = 'rgba(6,4,10,0.62)';
    ctx.fill();
    ctx.lineWidth = 2;
    ctx.strokeStyle = 'rgba(255,231,166,0.55)';
    ctx.stroke();

    ctx.fillStyle = gold;
    fitFont(ctx, face.typeLine, 'bold', SERIF, 25, 500);
    ctx.fillText(face.typeLine, 64, 672);
    ctx.fillStyle = 'rgba(255,255,255,0.9)';
    ctx.font = `italic 27px ${SERIF}`;
    ctx.textBaseline = 'alphabetic';
    wrapText(ctx, face.flavour, 64, 728, 512, 36);

    footer(ctx, face, p.light);
    return c;
}

let backCanvas;
/** The shared card back. */
export function drawCardBack() {
    if (backCanvas) return backCanvas;
    const [c, ctx] = canvas(FACE_PX_W, FACE_PX_H);
    roundRect(ctx, 0, 0, FACE_PX_W, FACE_PX_H, 34);
    ctx.fillStyle = '#0a0a0c';
    ctx.fill();

    const g = ctx.createRadialGradient(320, 448, 40, 320, 448, 520);
    g.addColorStop(0, '#3b2a6b');
    g.addColorStop(1, '#120b26');
    roundRect(ctx, 16, 16, FACE_PX_W - 32, FACE_PX_H - 32, 24);
    ctx.fillStyle = g;
    ctx.fill();
    speckle(ctx, FACE_PX_W, FACE_PX_H, 3000, 0.12, 7);

    // Diamond lattice.
    ctx.save();
    roundRect(ctx, 16, 16, FACE_PX_W - 32, FACE_PX_H - 32, 24);
    ctx.clip();
    ctx.strokeStyle = 'rgba(232,196,110,0.12)';
    ctx.lineWidth = 2;
    for (let i = -20; i < 40; i++) {
        ctx.beginPath(); ctx.moveTo(i * 40, 0); ctx.lineTo(i * 40 + 896, 896); ctx.stroke();
        ctx.beginPath(); ctx.moveTo(i * 40, 0); ctx.lineTo(i * 40 - 896, 896); ctx.stroke();
    }
    ctx.restore();

    // Mandala.
    ctx.save();
    ctx.translate(320, 448);
    ctx.strokeStyle = '#e8c46e';
    for (const [r, w] of [[230, 4], [214, 1.5], [150, 3], [92, 2]]) {
        ctx.lineWidth = w;
        ctx.beginPath(); ctx.arc(0, 0, r, 0, Math.PI * 2); ctx.stroke();
    }
    ctx.lineWidth = 2;
    for (let i = 0; i < 24; i++) {
        ctx.rotate(Math.PI / 12);
        ctx.beginPath();
        ctx.moveTo(0, 92);
        ctx.quadraticCurveTo(28, 150, 0, 214);
        ctx.quadraticCurveTo(-28, 150, 0, 92);
        ctx.stroke();
    }
    const core = ctx.createRadialGradient(0, 0, 4, 0, 0, 70);
    core.addColorStop(0, '#fff6d8');
    core.addColorStop(1, '#c08a2e');
    ctx.fillStyle = core;
    ctx.beginPath();
    ctx.moveTo(0, -64); ctx.lineTo(46, 0); ctx.lineTo(0, 64); ctx.lineTo(-46, 0);
    ctx.closePath();
    ctx.fill();
    ctx.restore();

    ctx.fillStyle = '#e8c46e';
    ctx.textAlign = 'center';
    ctx.textBaseline = 'middle';
    ctx.font = `bold 44px ${SERIF}`;
    ctx.fillText('F O R T U I T O U S', 320, 120);
    ctx.font = `20px ${SERIF}`;
    ctx.fillText('same seed · same pack · same context', 320, 790);

    ctx.lineWidth = 6;
    ctx.strokeStyle = '#e8c46e';
    roundRect(ctx, 30, 30, FACE_PX_W - 60, FACE_PX_H - 60, 18);
    ctx.stroke();
    backCanvas = c;
    return c;
}

// ---------------------------------------------------------------------------------------------
// Pack wrapper

export const PACK_W = 2.9;
export const PACK_H = 4.4;
export const PACK_LID = 0.5; // world units above the tear line

export function drawPackFront(pack) {
    const p = palette(pack.setId);
    const [c, ctx] = canvas(512, Math.round(512 * PACK_H / PACK_W));
    const W = c.width, H = c.height;
    const tearY = H * (PACK_LID / PACK_H);

    const bg = ctx.createLinearGradient(0, 0, 0, H);
    bg.addColorStop(0, p.dark);
    bg.addColorStop(0.45, p.frameHi);
    bg.addColorStop(1, p.dark);
    ctx.fillStyle = bg;
    ctx.fillRect(0, 0, W, H);

    const glow = ctx.createRadialGradient(W / 2, H * 0.42, 10, W / 2, H * 0.42, W * 0.8);
    glow.addColorStop(0, p.glow);
    glow.addColorStop(0.35, `${p.accent}88`);
    glow.addColorStop(1, 'rgba(0,0,0,0)');
    ctx.fillStyle = glow;
    ctx.fillRect(0, 0, W, H);

    // Sheen stripes.
    ctx.save();
    ctx.globalAlpha = 0.08;
    ctx.fillStyle = '#ffffff';
    for (let i = -4; i < 12; i++) {
        ctx.beginPath();
        ctx.moveTo(i * 70, 0); ctx.lineTo(i * 70 + 26, 0);
        ctx.lineTo(i * 70 + 26 - H * 0.5, H); ctx.lineTo(i * 70 - H * 0.5, H);
        ctx.fill();
    }
    ctx.restore();

    ctx.shadowColor = p.glow;
    ctx.shadowBlur = 40;
    drawEmblem(ctx, pack.setId, W / 2, H * 0.42, 150, p.light, p.dark);
    ctx.shadowBlur = 0;

    ctx.textAlign = 'center';
    ctx.textBaseline = 'middle';
    ctx.fillStyle = p.light;
    ctx.strokeStyle = p.dark;
    ctx.lineWidth = 8;
    ctx.font = `bold 72px ${SERIF}`;
    ctx.strokeText(pack.setName.toUpperCase(), W / 2, H * 0.7);
    ctx.fillText(pack.setName.toUpperCase(), W / 2, H * 0.7);
    ctx.font = `600 26px ${SANS}`;
    ctx.fillText(`BOOSTER  ·  ${pack.slots.length} CARDS`, W / 2, H * 0.77);
    ctx.font = `bold 22px ${SERIF}`;
    ctx.globalAlpha = 0.8;
    ctx.fillText('◆ FORTUITOUS', W / 2, H * 0.93);
    ctx.globalAlpha = 1;

    // Tear line.
    ctx.setLineDash([14, 10]);
    ctx.lineWidth = 3;
    ctx.strokeStyle = 'rgba(255,255,255,0.75)';
    ctx.beginPath(); ctx.moveTo(10, tearY); ctx.lineTo(W - 10, tearY); ctx.stroke();
    ctx.setLineDash([]);
    ctx.font = `bold 20px ${SANS}`;
    ctx.fillStyle = 'rgba(255,255,255,0.85)';
    ctx.fillText('✂  TEAR HERE  ▸▸▸', W / 2, tearY - 22);
    return c;
}

export function drawPackBack(pack) {
    const p = palette(pack.setId);
    const [c, ctx] = canvas(512, Math.round(512 * PACK_H / PACK_W));
    const W = c.width, H = c.height;
    const bg = ctx.createLinearGradient(0, 0, W, H);
    bg.addColorStop(0, p.frame);
    bg.addColorStop(1, p.dark);
    ctx.fillStyle = bg;
    ctx.fillRect(0, 0, W, H);
    ctx.globalAlpha = 0.12;
    drawEmblem(ctx, pack.setId, W / 2, H / 2, 200, p.light);
    ctx.globalAlpha = 1;

    ctx.fillStyle = p.light;
    ctx.textAlign = 'center';
    ctx.font = `bold 34px ${SERIF}`;
    ctx.fillText(pack.packName, W / 2, H * 0.2);
    ctx.textAlign = 'left';
    ctx.font = `24px ${SANS}`;
    let y = H * 0.3;
    for (const line of pack.contents) {
        y = wrapText(ctx, `• ${line}`, 44, y, W - 88, 32) + 46;
    }
    ctx.font = `italic 19px ${SERIF}`;
    ctx.globalAlpha = 0.75;
    wrapText(ctx, 'Contents are decided on the server by Fortuitous. Same seed, same content, same algorithm and same context — same cards.', 44, H * 0.82, W - 88, 26);
    ctx.globalAlpha = 1;
    return c;
}

// ---------------------------------------------------------------------------------------------
// Holo foil

/**
 * An additive holographic layer. The rainbow shifts with the angle you look at the card from,
 * which is what sells a foil as a foil.
 */
export function foilMaterial(strength, prismatic = false) {
    return new THREE.ShaderMaterial({
        transparent: true,
        depthWrite: false,
        blending: THREE.AdditiveBlending,
        uniforms: {
            uTime: { value: 0 },
            uStrength: { value: strength },
            uPrismatic: { value: prismatic ? 1 : 0 },
        },
        vertexShader: /* glsl */`
            varying vec2 vUv;
            varying vec3 vView;
            void main() {
                vUv = uv;
                vec3 camLocal = (inverse(modelMatrix) * vec4(cameraPosition, 1.0)).xyz;
                vView = normalize(camLocal - position);
                gl_Position = projectionMatrix * modelViewMatrix * vec4(position, 1.0);
            }`,
        fragmentShader: /* glsl */`
            uniform float uTime;
            uniform float uStrength;
            uniform float uPrismatic;
            varying vec2 vUv;
            varying vec3 vView;
            float hash(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
            void main() {
                float band = vUv.x * 1.2 + vUv.y * 0.8 + vView.x * 2.2 + vView.y * 1.6;
                vec3 rainbow = 0.5 + 0.5 * cos(6.28318 * (band + vec3(0.0, 0.33, 0.67)));
                float stripes = smoothstep(0.45, 1.0, sin((vUv.x - vUv.y) * 38.0 + vView.x * 12.0) * 0.5 + 0.5);
                float sweep = smoothstep(0.18, 0.0, abs(fract(vUv.x + vUv.y * 0.6 - vView.x * 1.5 - uTime * 0.07) - 0.5));
                vec2 cell = floor(vUv * vec2(90.0, 126.0));
                float sparkle = step(0.985, hash(cell + floor(uTime * 2.0 + hash(cell) * 6.0)));
                vec3 col = rainbow * (0.16 + 0.24 * stripes) + vec3(sweep) * 0.22;
                col += sparkle * mix(vec3(1.0), rainbow, 0.4) * (0.35 + 0.5 * uPrismatic);
                col *= 1.0 + uPrismatic * 0.25;
                gl_FragColor = vec4(col * uStrength, 1.0);
            }`,
    });
}

export function setNames() { return Object.keys(SETS); }
