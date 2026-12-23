// O "jogo" da página inicial: um voo por um vale nevado, desenhado na hora com WebGL, com o FPS medido de verdade.
/** Desenha em `canvas` e devolve { fps }: quadros no último segundo, ou null quando está parado. null se não houver WebGL. */
function sensoraScene(canvas, still) {
  const gl = canvas.getContext("webgl2", { alpha: true, antialias: true, powerPreference: "low-power" });
  if (!gl) return null;

  const program = gl.createProgram();
  const shader = (type, source) => {
    const s = gl.createShader(type);
    gl.shaderSource(s, "#version 300 es\nprecision highp float;\n" + source);
    gl.compileShader(s);
    gl.attachShader(program, s);
  };
  // O terreno é uma malha presa à câmera; a altura de cada ponto sai do ruído na posição dele no mundo.
  shader(gl.VERTEX_SHADER, `
    in vec2 cell; uniform vec3 eye; uniform float aspect; out vec3 world; out float far;
    uint mixed(uvec2 p) { p = 1103515245U * ((p >> 1U) ^ p.yx); uint n = 1103515245U * (p.x ^ (p.y >> 3U)); return n ^ (n >> 16U); }
    float hash(ivec2 p) { return float(mixed(uvec2(p + 4096)) & 0xffffU) / 65535.; }
    float noise(vec2 p) {
      ivec2 i = ivec2(floor(p)); vec2 f = fract(p); f = f * f * (3. - 2. * f);
      return mix(mix(hash(i), hash(i + ivec2(1, 0)), f.x), mix(hash(i + ivec2(0, 1)), hash(i + ivec2(1, 1)), f.x), f.y);
    }
    float ridges(vec2 p) {
      float sum = 0., size = .55;
      for (int k = 0; k < 4; k++) { float n = 1. - abs(noise(p) * 2. - 1.); sum += size * n * n; p = mat2(1.6, 1.2, -1.2, 1.6) * p; size *= .48; }
      return sum;
    }
    float river(float z) { return sin(z * .11) * 2.4 + sin(z * .047) * 3.2; }
    void main() {
      vec2 at = vec2(cell.x, cell.y + floor(eye.z / .5) * .5);
      float side = abs(at.x - river(at.y));
      float height = ridges(at * .13) * 9. * smoothstep(.6, 11., side) + noise(at * .9) * .28 * smoothstep(.5, 2., side);
      world = vec3(at.x, height, at.y);
      vec3 v = world - vec3(river(eye.z + 3.) * .82, eye.y, eye.z);
      float turn = (river(eye.z + 9.) - river(eye.z + 3.)) * -.05;
      v.xz = mat2(cos(turn), sin(turn), -sin(turn), cos(turn)) * v.xz;
      v.yz = mat2(.995, .0998, -.0998, .995) * v.yz;
      far = v.z;
      gl_Position = vec4(v.x * 1.75 / aspect, v.y * 1.75, v.z * 1.002 - .2, v.z);
    }`);
  // Cada triângulo com um tom só: neve no plano, pedra no íngreme, e a distância some na cor do céu.
  shader(gl.FRAGMENT_SHADER, `
    in vec3 world; in float far; out vec4 color;
    void main() {
      vec3 n = normalize(cross(dFdx(world), dFdy(world))); if (n.y < 0.) n = -n;
      float light = clamp(dot(n, normalize(vec3(-.62, .55, -.35))), 0., 1.);
      vec3 snow = mix(vec3(.66, .75, .86), vec3(.955, .97, .985), smoothstep(.12, .75, light));
      vec3 rock = mix(vec3(.30, .35, .43), vec3(.58, .62, .68), light);
      vec3 c = mix(rock, snow, smoothstep(.52, .66, n.y));
      if (world.y < .02) c = vec3(.78, .87, .94);
      float fog = 1. - exp(-pow(far * .021, 2.2));
      color = vec4(mix(c, vec3(.90, .935, .96), fog), 1.);
    }`);
  gl.linkProgram(program);
  if (!gl.getProgramParameter(program, gl.LINK_STATUS)) return null;
  gl.useProgram(program);

  const W = 190, D = 116, STEP = .5, points = [], corners = [];
  for (let z = 0; z <= D; z++) for (let x = 0; x <= W; x++) {
    points.push((x - W / 2) * STEP, z * STEP);
    const a = z * (W + 1) + x, below = a + W + 1;
    if (x < W && z < D) corners.push(a, a + 1, below, a + 1, below + 1, below);
  }
  gl.bindBuffer(gl.ARRAY_BUFFER, gl.createBuffer());
  gl.bufferData(gl.ARRAY_BUFFER, new Float32Array(points), gl.STATIC_DRAW);
  gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, gl.createBuffer());
  gl.bufferData(gl.ELEMENT_ARRAY_BUFFER, new Uint16Array(corners), gl.STATIC_DRAW);
  gl.enableVertexAttribArray(gl.getAttribLocation(program, "cell"));
  gl.vertexAttribPointer(gl.getAttribLocation(program, "cell"), 2, gl.FLOAT, false, 0, 0);
  gl.enable(gl.DEPTH_TEST);
  const eye = gl.getUniformLocation(program, "eye"), aspect = gl.getUniformLocation(program, "aspect");

  let z = 40, last = 0, frames = 0, since = 0, seconds = 0, handle = 0;
  const scene = { fps: null };
  function draw() {
    const dpr = Math.min(devicePixelRatio || 1, 2), w = Math.round(canvas.clientWidth * dpr), h = Math.round(canvas.clientHeight * dpr);
    if (canvas.width !== w || canvas.height !== h) { canvas.width = w; canvas.height = h; }
    gl.viewport(0, 0, w, h);
    gl.clear(gl.COLOR_BUFFER_BIT | gl.DEPTH_BUFFER_BIT);
    gl.uniform3f(eye, 0, 2.7 + Math.sin(z * .09) * .35, z);
    gl.uniform1f(aspect, w / h);
    gl.drawElements(gl.TRIANGLES, corners.length, gl.UNSIGNED_SHORT, 0);
  }
  function frame(t) {
    handle = requestAnimationFrame(frame);
    z += Math.min(t - last || 0, 60) * .0016;
    last = t;
    frames++;
    // O primeiro segundo não conta: é quando a placa de vídeo ainda está preparando tudo.
    if (t - since >= 1000) { scene.fps = ++seconds > 2 ? Math.round(frames * 1000 / (t - since)) : null; frames = 0; since = t; }
    draw();
  }
  // Só anda enquanto está na tela.
  const stop = () => { cancelAnimationFrame(handle); handle = 0; scene.fps = null; since = seconds = frames = 0; };
  new IntersectionObserver(([e]) => {
    if (e.isIntersecting) { draw(); if (!still && !handle) { last = 0; handle = requestAnimationFrame(frame); } }
    else stop();
  }).observe(canvas);
  new ResizeObserver(() => { if (!handle) draw(); }).observe(canvas);
  return scene;
}
