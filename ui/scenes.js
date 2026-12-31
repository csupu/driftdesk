// Moving wallpapers. Each is one GPU shader that gets time, size, the pointer-free uv and three colours.
const HEAD = `precision highp float; uniform float t; uniform vec2 r; uniform vec3 a, b, c;
float h(vec2 p) { p = fract(p * vec2(123.34, 456.21)); p += dot(p, p + 45.32); return fract(p.x * p.y); }
float n(vec2 p) { vec2 i = floor(p), f = fract(p); f = f * f * (3. - 2. * f); return mix(mix(h(i), h(i + vec2(1, 0)), f.x), mix(h(i + vec2(0, 1)), h(i + 1.), f.x), f.y); }
float f(vec2 p) { float v = 0., k = .5; for (int i = 0; i < 5; i++) { v += k * n(p); p = p * 2.03 + 17.; k *= .5; } return v; }
vec3 draw(vec2 u, vec2 p);
void main() { vec2 u = gl_FragCoord.xy / r, p = (gl_FragCoord.xy - .5 * r) / r.y; vec3 o = draw(u, p); gl_FragColor = vec4(o + (h(gl_FragCoord.xy + fract(t)) - .5) / 160., 1); }
`;
export const scenes = {
  Aurora: `vec3 draw(vec2 u, vec2 p) { vec3 o = mix(a, a * .35, u.y); float s = step(.9975, h(floor(gl_FragCoord.xy / 2.))) * u.y; o += s * (.5 + .5 * sin(t * 2. + h(floor(gl_FragCoord.xy / 2.)) * 90.));
    for (int i = 0; i < 3; i++) { float k = float(i), y = .42 + .13 * k + .16 * (f(vec2(u.x * 2.2 + k * 4., t * .06 + k)) - .5), d = u.y - y, ray = .55 + .45 * n(vec2(u.x * 46. + k * 9., t * .35)); o += mix(b, c, clamp(d * 3.2 + .3 * k, 0., 1.)) * ray * smoothstep(-.03, .02, d) * exp(-max(d, 0.) * 5.5) * .62; }
    float m = .13 + .1 * f(vec2(u.x * 3., 2.)); return mix(o, a * .22, smoothstep(m + .004, m, u.y)); }`,
  'Night drive': `vec3 draw(vec2 u, vec2 p) { float hz = -.06; vec3 o = mix(b * .75, a, smoothstep(hz, .5, p.y)); vec2 q = p - vec2(0, .13); float d = length(q), cut = step(.35 + .5 * clamp((.13 - q.y) * 2.6, 0., 1.), fract(q.y * 22. + t * .25) + step(.03, q.y)); o = mix(o, mix(b, c, clamp(q.y * 2.2 + .5, 0., 1.)), smoothstep(.232, .228, d) * cut); o += b * .28 * exp(-d * 4.);
    if (p.y < hz) { float z = .11 / (hz - p.y); vec2 g = vec2(p.x * z * 5., z * 3. + t * .9); vec2 e = abs(fract(g) - .5); float w = .02 + .012 * z; float l = smoothstep(.5 - w * 2., .5, max(e.x, e.y)); o = mix(a * .35, b * 1.25, l * exp(-z * .16)); } return o + b * .35 * exp(-abs(p.y - hz) * 60.); }`,
  'Deep space': `vec3 draw(vec2 u, vec2 p) { float q = f(p * 2. + t * .012), w = f(p * 2.6 + q * 2.2 - t * .02); vec3 o = a * (.35 + .5 * u.y); o += b * pow(w, 3.) * 2.1 + c * pow(q * w, 2.) * 3.2;
    for (int i = 0; i < 4; i++) { float k = float(i), z = fract(k / 4. + t * .012); vec2 g = p * mix(26., 3., z) + k * 31., id = floor(g), e = fract(g) - .5; float s = h(id + k); vec2 off = (vec2(s, fract(s * 71.)) - .5) * .7; o += step(.86, s) * smoothstep(.09, 0., length(e - off)) * z * (1. - z) * 3.4 * mix(vec3(1), c, .4); } return o; }`,
  'Slow waves': `vec3 draw(vec2 u, vec2 p) { vec3 o = mix(a, mix(a, b, .5), u.y); for (int i = 0; i < 7; i++) { float k = float(i) / 6., y = .74 - k * .62 + .055 * sin(u.x * (3.2 + k * 2.) + t * (.18 + k * .16) + k * 5.) + .03 * sin(u.x * 8. - t * .24 + k * 11.); float d = y - u.y; vec3 col = mix(c, a, pow(k, .8)); col = mix(col, b, .3 * (1. - k)); o = mix(o, col + .16 * exp(-max(d, 0.) * 42.), smoothstep(0., .0025, d)); } return o; }`,
  'Rain window': `vec3 draw(vec2 u, vec2 p) { vec2 o2 = vec2(0); float trail = 0.; for (int i = 0; i < 3; i++) { float k = float(i), sc = 6. + k * 5.; vec2 g = p * vec2(sc, sc * .42) + k * 7.3; float col = floor(g.x); g.y += t * (.16 + .13 * h(vec2(col, k))) + h(vec2(col, 3.)) * 9.; vec2 id = floor(g), e = fract(g) - .5; float s = h(id + k * 13.); vec2 c0 = vec2((s - .5) * .6, -.2 + .1 * sin(t + s * 20.)); vec2 d = (e - c0) * vec2(1., 2.4); float m = smoothstep(.13, .05, length(d)) * step(.42, s); o2 += d * m * 1.6; trail += smoothstep(.05, .0, abs(e.x - c0.x)) * smoothstep(-.2, .5, e.y) * step(.42, s) * .13; }
    vec2 q = p + o2 - vec2(0., trail * .1); vec3 o = mix(a, a * .5, u.y); for (int i = 0; i < 26; i++) { float k = float(i), s = h(vec2(k, 4.)), z = h(vec2(k, 9.)); vec2 l = vec2((s - .5) * 2.2 + .02 * sin(t * .1 + k), (z - .62) * .8); float rad = .035 + .06 * h(vec2(k, 2.)); o += mix(b, c, h(vec2(k, 6.))) * smoothstep(rad, rad * .72, length(q - l)) * (.13 + .2 * h(vec2(k, 1.))); } return o + trail * c * .25 + length(o2) * .5; }`,
  'Silk': `vec3 draw(vec2 u, vec2 p) { vec2 q = p * 1.3; for (int i = 1; i < 6; i++) { float k = float(i); q.x += .55 / k * sin(k * 1.5 * q.y + t * .16 + k); q.y += .5 / k * cos(k * 1.4 * q.x + t * .13 + k * 2.); } float v = .5 + .5 * sin(q.x * 2.2 + q.y * 1.6), e = pow(.5 + .5 * cos(q.x * 3. - q.y * 2.), 7.); return mix(mix(a, b, v), c, e * .75) * (.55 + .45 * v); }`,
  'Firefly forest': `vec3 draw(vec2 u, vec2 p) { vec3 o = mix(mix(a, b, .55), a, u.y); for (int i = 0; i < 4; i++) { float k = float(i), sc = 5. + k * 3.; float x = p.x * (9. - k * 1.7) + k * 13. + t * .008 * (k + 1.), id = floor(x), e = abs(fract(x) - .5 + .1 * (n(vec2(p.y * 3., id)) - .5)); float w = .06 + .16 * h(vec2(id, k)); float tree = smoothstep(w, w - .025, e) * step(.35, h(vec2(id, k + 7.))); float leaf = smoothstep(.5, .56, f(p * sc + k * 9. + vec2(.05 * sin(t * .3), 0)) * (.35 + u.y * 1.05)); o = mix(o, mix(mix(a, b, .42), a * .3, (k + 1.) / 4.), max(tree, leaf)); o += b * .035 * f(vec2(p.x * 2. - t * .04, p.y * 5. + k)) * (1. - u.y); }
    for (int i = 0; i < 22; i++) { float k = float(i); vec2 l = vec2(sin(t * .07 * (1. + h(vec2(k, 1.))) + k * 2.4) * .85, -.18 + .3 * sin(t * .09 + k * 1.7)); o += c * (.0011 / (dot(p - l, p - l) + .0006)) * pow(.5 + .5 * sin(t * (.7 + h(vec2(k, 5.))) + k * 9.), 3.) * .45; } return o; }`,
  'Drifting petals': `vec3 draw(vec2 u, vec2 p) { vec3 o = mix(b, a, u.y); o = mix(o, c, .35 * exp(-length(p - vec2(.45, .3)) * 2.4)); float m = .24 + .13 * f(vec2(u.x * 2.4, 1.)); o = mix(o, mix(a, b, .35), smoothstep(m + .003, m, u.y)); m = .12 + .15 * f(vec2(u.x * 3.6 + 5., 4.)); o = mix(o, a * .62, smoothstep(m + .003, m, u.y));
    for (int i = 0; i < 5; i++) { float k = float(i), sc = 3. + k * 1.9; vec2 g = p * sc + vec2(-t * (.1 + .03 * k) + .25 * sin(t * .3 + k + p.y * 3.), t * (.17 + .03 * k)) + k * 17., id = floor(g), e = fract(g) - .5; float s = h(id + k), an = t * (.5 + s) + s * 40.; e -= (vec2(s, fract(s * 57.)) - .5) * .55; e = mat2(cos(an), -sin(an), sin(an), cos(an)) * e; e.y /= .35 + .3 * abs(cos(an * .7)); o = mix(o, mix(c, vec3(1), .25 * s), step(.45, s) * smoothstep(.085, .068, length(e)) * (.9 - k * .1)); } return o; }`,
};
/** Ready-made looks: scene colours (dark, middle, light), the accent for widgets, and card style. */
export const designs = {
  Northern: { kind: 'Aurora', colors: ['#07132b', '#1fc8a0', '#7a5cff'], accent: [160, 70, 70], card: 45, radius: 14, font: 'Segoe UI Variable Display' },
  'Miami 1986': { kind: 'Night drive', colors: ['#150a35', '#f0368f', '#ffc64a'], accent: [330, 90, 74], card: 55, radius: 4, font: 'Bahnschrift' },
  Voyager: { kind: 'Deep space', colors: ['#060a1c', '#4a3bb8', '#ffb38a'], accent: [22, 95, 76], card: 40, radius: 18, font: 'Segoe UI Variable Display' },
  Tideline: { kind: 'Slow waves', colors: ['#06263a', '#1d7f8c', '#f2d9a6'], accent: [40, 75, 78], card: 50, radius: 22, font: 'Segoe UI Variable Display' },
  'Late bus': { kind: 'Rain window', colors: ['#141a24', '#e8743b', '#58a6e0'], accent: [24, 85, 72], card: 55, radius: 10, font: 'Segoe UI Variable Display' },
  Mocha: { kind: 'Silk', colors: ['#1e1e2e', '#6c5a9c', '#f5c2e7'], accent: [316, 70, 84], card: 60, radius: 16, font: 'Segoe UI Variable Display' },
  Gruvbox: { kind: 'Silk', colors: ['#282828', '#9d5a1c', '#fabd2f'], accent: [42, 90, 66], card: 70, radius: 0, font: 'Consolas' },
  Hollow: { kind: 'Firefly forest', colors: ['#061611', '#2c6b57', '#f4f08a'], accent: [68, 75, 74], card: 50, radius: 12, font: 'Segoe UI Variable Display' },
  Hanami: { kind: 'Drifting petals', colors: ['#46365c', '#c9809c', '#ffd3de'], accent: [345, 90, 86], card: 45, radius: 20, font: 'Yu Gothic UI' },
  Nord: { kind: 'Aurora', colors: ['#2e3440', '#5e81ac', '#88c0d0'], accent: [193, 43, 72], card: 60, radius: 8, font: 'Segoe UI Variable Display' },
  Ink: { kind: 'Slow waves', colors: ['#0b0b0d', '#3a3a40', '#c9c9cf'], accent: [0, 0, 86], card: 60, radius: 2, font: 'Georgia' },
};
const rgb = hex => [1, 3, 5].map(i => parseInt(hex.slice(i, i + 2), 16) / 255);

/** Draws scenes on a canvas. show(scene) starts or changes it, show(null) stops and frees the GPU. */
export class Scene {
  constructor(canvas, opts = {}) {
    this.canvas = canvas; this.gl = canvas.getContext('webgl', { antialias: false, alpha: false, powerPreference: 'low-power', ...opts });
    const g = this.gl; g.bindBuffer(g.ARRAY_BUFFER, g.createBuffer()); g.bufferData(g.ARRAY_BUFFER, new Float32Array([-1, -1, 3, -1, -1, 3]), g.STATIC_DRAW); g.enableVertexAttribArray(0); g.vertexAttribPointer(0, 2, g.FLOAT, false, 0, 0);
    this.clock = 40; this.programs = {};
  }
  use(kind) {
    const g = this.gl; if (this.programs[kind]) return this.programs[kind];
    const p = g.createProgram();
    for (const [type, src] of [[g.VERTEX_SHADER, 'attribute vec2 q; void main() { gl_Position = vec4(q, 0, 1); }'], [g.FRAGMENT_SHADER, HEAD + scenes[kind]]]) {
      const s = g.createShader(type); g.shaderSource(s, src); g.compileShader(s);
      if (!g.getShaderParameter(s, g.COMPILE_STATUS)) throw new Error(`Scene ${kind}: ${g.getShaderInfoLog(s)}`);
      g.attachShader(p, s);
    }
    g.bindAttribLocation(p, 0, 'q'); g.linkProgram(p);
    return this.programs[kind] = { p, u: Object.fromEntries(['t', 'r', 'a', 'b', 'c'].map(n => [n, g.getUniformLocation(p, n)])) };
  }
  paint(scene, w, h, t) {
    const g = this.gl, { p, u } = this.use(scene.kind), [a, b, c] = scene.colors.map(rgb);
    if (this.canvas.width !== w || this.canvas.height !== h) { this.canvas.width = w; this.canvas.height = h; }
    g.viewport(0, 0, w, h); g.useProgram(p); g.uniform1f(u.t, t); g.uniform2f(u.r, w, h); g.uniform3fv(u.a, a); g.uniform3fv(u.b, b); g.uniform3fv(u.c, c); g.drawArrays(g.TRIANGLES, 0, 3);
  }
  show(scene, paused = false, mode = { fps: 60, sharp: 1 }) {
    cancelAnimationFrame(this.raf); clearTimeout(this.wait); if (!scene?.kind || !scenes[scene.kind]) return;
    let last = 0; const still = !mode.fps || matchMedia('(prefers-reduced-motion: reduce)').matches, k = Math.min(1, (scene.quality ?? 70) / 100) * mode.sharp, step = 1000 / Math.min(scene.fps ?? 30, mode.fps || 1) - 4;
    const go = now => {
      if (!paused && !still) this.wait = setTimeout(() => { this.raf = requestAnimationFrame(go); }, step);
      this.clock += Math.min(now - last, 100) / 1000 * (scene.speed ?? 100) / 100; last = now;
      this.paint(scene, Math.round(innerWidth * devicePixelRatio * k), Math.round(innerHeight * devicePixelRatio * k), this.clock);
    };
    this.raf = requestAnimationFrame(go);
  }
}
let shots;
/** One still of each design as a data address, drawn once. */
export function thumbs() {
  if (shots) return shots;
  const s = new Scene(document.createElement('canvas'), { preserveDrawingBuffer: true }); shots = {};
  for (const [n, d] of Object.entries(designs)) { s.paint(d, 336, 192, 47); shots[n] = s.canvas.toDataURL('image/jpeg', .85); }
  s.gl.getExtension('WEBGL_lose_context')?.loseContext();
  return shots;
}
