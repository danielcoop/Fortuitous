// Sound, synthesised with Web Audio: no sample files to ship or license.
let ctx = null;
let master = null;
let noise = null;
let muted = false;

export function unlock() {
    if (ctx) {
        if (ctx.state === 'suspended') ctx.resume();
        return;
    }
    const AC = window.AudioContext || window.webkitAudioContext;
    if (!AC) return;
    ctx = new AC();
    master = ctx.createGain();
    master.gain.value = muted ? 0 : 0.5;
    master.connect(ctx.destination);
    noise = ctx.createBuffer(1, ctx.sampleRate, ctx.sampleRate);
    const data = noise.getChannelData(0);
    for (let i = 0; i < data.length; i++) data[i] = Math.random() * 2 - 1;
}

export function setMuted(value) {
    muted = value;
    if (master) master.gain.setTargetAtTime(muted ? 0 : 0.5, ctx.currentTime, 0.05);
}

const ready = () => ctx && !muted;

function noiseBurst({ dur = 0.1, freq = 2000, q = 1, type = 'bandpass', gain = 0.4, sweepTo = null, at = 0 }) {
    const t = ctx.currentTime + at;
    const src = ctx.createBufferSource();
    src.buffer = noise;
    const f = ctx.createBiquadFilter();
    f.type = type;
    f.frequency.setValueAtTime(freq, t);
    if (sweepTo) f.frequency.exponentialRampToValueAtTime(sweepTo, t + dur);
    f.Q.value = q;
    const g = ctx.createGain();
    g.gain.setValueAtTime(0.0001, t);
    g.gain.exponentialRampToValueAtTime(gain, t + Math.min(0.02, dur / 4));
    g.gain.exponentialRampToValueAtTime(0.0001, t + dur);
    src.connect(f).connect(g).connect(master);
    src.start(t, Math.random() * 0.5);
    src.stop(t + dur + 0.05);
}

function tone({ freq, dur = 0.3, type = 'sine', gain = 0.2, at = 0, slideTo = null }) {
    const t = ctx.currentTime + at;
    const o = ctx.createOscillator();
    o.type = type;
    o.frequency.setValueAtTime(freq, t);
    if (slideTo) o.frequency.exponentialRampToValueAtTime(slideTo, t + dur);
    const g = ctx.createGain();
    g.gain.setValueAtTime(0.0001, t);
    g.gain.exponentialRampToValueAtTime(gain, t + 0.01);
    g.gain.exponentialRampToValueAtTime(0.0001, t + dur);
    o.connect(g).connect(master);
    o.start(t);
    o.stop(t + dur + 0.05);
}

export function rip(amount = 1) {
    if (!ready()) return;
    noiseBurst({ dur: 0.07, freq: 2500 + Math.random() * 2000, q: 2.5, gain: 0.25 * amount });
}

export function pop() {
    if (!ready()) return;
    noiseBurst({ dur: 0.25, freq: 1800, q: 0.8, gain: 0.5, sweepTo: 400 });
    tone({ freq: 140, dur: 0.25, gain: 0.3, slideTo: 60 });
}

export function whoosh(strength = 1) {
    if (!ready()) return;
    noiseBurst({ dur: 0.3, freq: 300, q: 1.2, gain: 0.22 * strength, sweepTo: 2200 });
}

export function flip() {
    if (!ready()) return;
    noiseBurst({ dur: 0.05, freq: 3500, q: 3, gain: 0.25 });
    noiseBurst({ dur: 0.22, freq: 600, q: 1, gain: 0.18, sweepTo: 2600, at: 0.03 });
}

export function land(strength = 1) {
    if (!ready()) return;
    const s = Math.min(1, strength);
    noiseBurst({ dur: 0.08, freq: 900, type: 'lowpass', q: 0.7, gain: 0.35 * s });
    tone({ freq: 110, dur: 0.1, gain: 0.12 * s, slideTo: 70 });
}

/** A rising build for a rare-or-better reveal; returns a function that stops it. */
export function charge(rank, seconds) {
    if (!ready()) return () => { };
    const t = ctx.currentTime;
    const o = ctx.createOscillator();
    o.type = 'sawtooth';
    o.frequency.setValueAtTime(90, t);
    o.frequency.exponentialRampToValueAtTime(140 * rank, t + seconds);
    const f = ctx.createBiquadFilter();
    f.type = 'lowpass';
    f.frequency.setValueAtTime(300, t);
    f.frequency.exponentialRampToValueAtTime(2400 + rank * 600, t + seconds);
    const lfo = ctx.createOscillator();
    lfo.frequency.setValueAtTime(4, t);
    lfo.frequency.linearRampToValueAtTime(14 + rank * 3, t + seconds);
    const lfoGain = ctx.createGain();
    lfoGain.gain.value = 0.06;
    const g = ctx.createGain();
    g.gain.setValueAtTime(0.0001, t);
    g.gain.exponentialRampToValueAtTime(0.12, t + seconds);
    lfo.connect(lfoGain).connect(g.gain);
    o.connect(f).connect(g).connect(master);
    o.start(t); lfo.start(t);
    return () => {
        const now = ctx.currentTime;
        g.gain.cancelScheduledValues(now);
        g.gain.setValueAtTime(g.gain.value, now);
        g.gain.exponentialRampToValueAtTime(0.0001, now + 0.08);
        o.stop(now + 0.1); lfo.stop(now + 0.1);
    };
}

/** The payoff: brighter and longer the rarer the card. */
export function chime(rank) {
    if (!ready()) return;
    const root = 523.25;
    const scale = [1, 1.25, 1.5, 2, 2.5, 3, 4];
    const notes = rank >= 4 ? 7 : rank >= 3 ? 5 : rank >= 2 ? 3 : 2;
    for (let i = 0; i < notes; i++) {
        tone({ freq: root * scale[i], dur: 0.6 + rank * 0.25, type: i % 2 ? 'triangle' : 'sine', gain: 0.12, at: i * (rank >= 3 ? 0.07 : 0.09) });
    }
    if (rank >= 3) {
        tone({ freq: 55, dur: 1.2, gain: 0.4, slideTo: 30 });
        noiseBurst({ dur: 0.9, freq: 1200, q: 0.5, gain: 0.3, sweepTo: 200 });
    }
    if (rank >= 4) {
        for (let i = 0; i < 10; i++) tone({ freq: 2000 + Math.random() * 3000, dur: 0.25, gain: 0.04, at: 0.3 + i * 0.06 });
    }
}

export function tick() {
    if (!ready()) return;
    tone({ freq: 1800, dur: 0.03, type: 'square', gain: 0.03 });
}
