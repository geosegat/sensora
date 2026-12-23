// A demonstração da página inicial: uma cópia da janela do Sensora com um PC de exemplo. Nenhuma leitura é de verdade.
// Os textos passam por sensoraT (base.js), que troca pelo inglês de en/palavras.js nas páginas em inglês.

// ---------- O PC de exemplo ----------
// As leituras andam a cada segundo. O modo (parado, jogando, no limite) é escolhido ao lado do S.
const sensoraPc = (() => {
  const goals = {
    cpu: [46, 66, 88], gpu: [45, 72, 91], ssd: [37, 43, 48], hd: [34, 36, 38], socket: [40, 46, 55],
    cpuLoad: [7, 44, 98], gpuLoad: [4, 96, 99], ram: [41, 58, 71],
  };
  const isLoad = key => key.endsWith("Load") || key === "ram";
  const log = Object.fromEntries(Object.keys(goals).map(key => [key, []]));
  const now = Object.fromEntries(Object.entries(goals).map(([key, [idle]]) => [key, idle]));

  const step = (mode, speed) => {
    for (const [key, goal] of Object.entries(goals)) {
      const pull = isLoad(key) ? .4 : speed, noise = isLoad(key) ? 3 : .9;
      now[key] = Math.max(1, Math.min(100, now[key] + (goal[mode] - now[key]) * pull + (Math.random() - .5) * noise));
      log[key].push(now[key]);
      if (log[key].length > 600) log[key].shift();
    }
  };
  // Quatro minutos de passado, com o jogo abrindo no meio, pra já ter o que ver no gráfico.
  for (let i = 0; i < 250; i++) step(i > 125 ? 1 : 0, .05);

  return {
    mode: 1,
    isLoad,
    step() { step(this.mode, .2); },
    /** Vai direto pro modo escolhido, pra quem pediu menos movimento. */
    jump() { for (const [key, goal] of Object.entries(goals)) now[key] = goal[this.mode]; step(this.mode, .2); },
    /** "cpu" ou "cpu+3": a leitura do processador, ou a dela com uma diferença fixa (os núcleos). */
    read(key) { const [base, plus = 0] = key.split("+"); return now[base] + Number(plus); },
    past(key) { const [base, plus = 0] = key.split("+"); return log[base].map(v => v + Number(plus)); },
    /** A temperatura do S: a média do processador e da placa de vídeo. */
    average() { return (now.cpu + now.gpu) / 2; },
  };
})();

// ---------- O widget, no cartão e nas linhas do modo jogo ----------
const sensoraWidget = {
  // Verde abaixo de 50, laranja a partir de 50, vermelho a partir de 80. O FPS é ao contrário: 60 e 30.
  color: (v, fps) => fps ? (v >= 60 ? "#30C46C" : v >= 30 ? "#FFA31A" : "#EF4444") : v >= 80 ? "#EF4444" : v >= 50 ? "#FFA31A" : "#30C46C",
  fahrenheit: false,
  temp(v) { return this.fahrenheit ? `${Math.round(v * 9 / 5 + 32)} °F` : `${Math.round(v)} °C`; },

  card(rows, close = false) {
    return `<header><img src="${sensoraRoot}assets/Sensora-256.png" alt="">Sensora${close ? `<button type="button" aria-label="${sensoraT("Fechar o widget")}">×</button>` : ""}</header>` + rows.map(([label, key, value]) => {
      const fps = key === "fps", v = fps ? value : sensoraPc.read(key), text = fps ? v ?? "—" : sensoraPc.isLoad(key) ? `${Math.round(v)} %` : this.temp(v);
      return `<div><span>${sensoraT(label)}</span><b style="color:${this.color(v, fps)}">${text}</b></div><i style="color:${this.color(v, fps)};--w:${Math.min(100, (v ?? 0) / (fps ? 1.44 : 1))}%"></i>`;
    }).join("");
  },

  /** As linhas do modo jogo: [nome, temperatura, uso], cada valor com o texto e a cor. */
  lines(fps) {
    const temp = key => [this.temp(sensoraPc.read(key)), this.color(sensoraPc.read(key))], load = key => [`${Math.round(sensoraPc.read(key))} %`, this.color(sensoraPc.read(key))];
    return [["FPS", fps === null ? ["—", "#9AA0AB"] : [fps, this.color(fps, true)]], ["CPU", temp("cpu"), load("cpuLoad")], ["GPU", temp("gpu"), load("gpuLoad")], ["RAM", null, load("ram")]];
  },
};

// ---------- A janela ----------
const sensoraDemo = (() => {
  const t = sensoraT, locale = sensoraEnglish ? "en-US" : "pt-BR";
  const decimal = text => sensoraEnglish ? text : text.replace(".", ",");
  const app = document.getElementById("app");
  const $ = selector => app.querySelector(selector);
  const temp = v => sensoraWidget.temp(v);
  const started = Date.now() - (3 * 60 + 12) * 6e4;
  const version = sensoraVersions[0].v;

  // Uma temperatura, com o quadradinho que abre o gráfico.
  const open = new Set(["gpu"]);
  const T = (key, name) => `<button type="button" class="temp" data-temp="${key}" aria-expanded="${open.has(key)}" aria-label="${t(name)}: ${t("abrir ou fechar o gráfico")}"><span></span><canvas width="12" height="13"></canvas></button>`;
  const graph = key => open.has(key) ? `<canvas class="graph" data-graph="${key}"></canvas>` : "";
  const L = (key, text) => `<span data-load="${key}" data-text="${text}"></span>`;

  // Páginas de detalhe: grupos com [rótulo, valor] e, embaixo, os sensores da peça.
  const pages = [
    { id: "resumo", icon: "clipboard-list", name: "Resumo" },
    { id: "sistema", icon: "windows", name: "Sistema", groups: {
      "Windows": [["Edição", "Windows 11 Pro"], ["Versão", "24H2"], ["Build", "26100.2605"], ["Arquitetura", "64 bits"], ["Idioma", "pt-BR"],
        ["Ligado desde", `${new Date(started).toLocaleDateString(locale, { dateStyle: sensoraEnglish ? "medium" : "short" })} ${new Date(started).toLocaleTimeString("pt-BR", { timeStyle: "short" })}`], ["Pasta do Windows", "C:\\Windows"]],
      "Memória do sistema": [["Memória física", "9,4 GB livres de 15,9 GB"], ["Memória virtual", "10,8 GB livres de 18,3 GB"]],
      "Segurança": [["Modo de inicialização", "UEFI"], ["Secure Boot", "Ligado"], ["Integridade da memória", "Ligada"], ["TPM", "Versão 2.0"], ["Antivírus", "Windows Defender"]],
    } },
    { id: "processador", icon: "processor", name: "Processador", groups: {
      "Geral": [["Modelo", "Intel(R) Core(TM) i5-10600K CPU @ 4.10GHz"], ["Fabricante", "Intel"], ["Núcleos", "6"], ["Threads", "12"], ["Arquitetura", "64 bits"], ["Virtualização", "Ligada na BIOS"]],
      "Frequência": [["Frequência base", "4.10 GHz"]],
      "Cache": [["Cache L1 (total)", "384 KB"], ["Cache L2 (total)", "1,5 MB"], ["Cache L3", "12 MB"]],
      "-Instruções suportadas": [["Conjuntos", "SSE, SSE2, SSE3, SSSE3, SSE4.1, SSE4.2, AVX, AVX2, FMA3, AES, CLMUL, BMI1, BMI2, POPCNT, LZCNT, x86-64"]],
    }, card: ["Intel Core i5-10600K", "", [["Núcleo mais quente", "T", "cpu+3"], ["Média dos núcleos", "T", "cpu+-1"], ["Pacote da CPU", "T", "cpu"],
      ["Núcleo 1", "T", "cpu+1"], ["Núcleo 2", "T", "cpu+-2"], ["Núcleo 3", "T", "cpu+3"], ["Núcleo 4", "T", "cpu+0"], ["Núcleo 5", "T", "cpu+-1"], ["Núcleo 6", "T", "cpu+-3"],
      ["Uso total", "L", "cpuLoad", "{} %"], ["Pacote da CPU", "L", "cpuLoad", "{w} W"]]] },
    { id: "memoria", icon: "memory", name: "Memória", groups: {
      "Slots": [["Slots na placa", "4"], ["Slots ocupados", "2"], ["Slots livres", "2"], ["Máximo suportado", "128 GB"]],
      "Memória": [["Tipo", "DDR4"], ["Tamanho total", "16 GB"], ["Canais", "Dual channel (canais A e B)"], ["Velocidade efetiva", "2667 MT/s"]],
      "Slot 1 · ChannelA-DIMM1 · vazio": [["Estado", "Vazio, sem pente instalado"]],
      "Slot 2 · ChannelA-DIMM2": [["Estado", "Ocupado"], ["Tamanho", "8 GB"], ["Tipo", "DDR4"], ["Fabricante", "Kingston"], ["Velocidade", "2667 MT/s"], ["Voltagem", "1,20 V"], ["Formato", "DIMM"]],
      "Slot 3 · ChannelB-DIMM1 · vazio": [["Estado", "Vazio, sem pente instalado"]],
      "Slot 4 · ChannelB-DIMM2": [["Estado", "Ocupado"], ["Tamanho", "8 GB"], ["Tipo", "DDR4"], ["Fabricante", "Kingston"], ["Velocidade", "2667 MT/s"], ["Voltagem", "1,20 V"], ["Formato", "DIMM"]],
    }, card: ["Memória RAM", "", [["Memória em uso", "L", "ram", "{} %"]]] },
    { id: "placamae", icon: "motherboard", name: "Placa-mãe", groups: {
      "Placa-mãe": [["Fabricante", "ASUSTeK COMPUTER INC."], ["Modelo", "PRIME Z490-P"], ["Revisão", "Rev 1.xx"]],
      "BIOS": [["Fabricante", "American Megatrends Inc."], ["Versão", "2403"], ["Data", "27/10/2021"], ["Versão SMBIOS", "3.2"]],
      "Slots PCI Express": [["PCIEX16_1", "Em uso"], ["PCIEX1_1", "Livre"], ["PCIEX1_2", "Livre"], ["PCIEX16_2", "Livre"]],
      "Dispositivos da placa": [["Áudio", "Realtek High Definition Audio"], ["Rede", "Realtek PCIe GbE Family Controller"]],
    }, card: ["Nuvoton NCT6798D", "", [["Soquete da CPU", "T", "socket"], ["Ventoinha #1", "L", "gpuLoad", "{fan} RPM"], ["Ventoinha #2", "L", "cpuLoad", "{fan} RPM"]]] },
    { id: "video", icon: "graphic-card", name: "Placa de vídeo", groups: {
      "NVIDIA GeForce RTX 2060": [["Fabricante", "NVIDIA"], ["Memória de vídeo", "6 GB"], ["Driver", "32.0.15.6614"], ["Resolução atual", "1920 × 1080"], ["Taxa de atualização", "144 Hz"], ["Profundidade de cor", "32 bits"]],
      "Monitor 1 · AOC 24G2W1G5": [["Fabricante (código)", "AOC"], ["Tamanho", "23,8\""], ["Fabricado em", "semana 14 de 2021"]],
    }, card: ["NVIDIA GeForce RTX 2060", "", [["Núcleo da GPU", "T", "gpu"], ["Ponto mais quente", "T", "gpu+9"], ["Núcleo da GPU", "L", "gpuLoad", "{} %"], ["Consumo da placa", "L", "gpuLoad", "{gw} W"]]] },
    { id: "armazenamento", icon: "drive", name: "Armazenamento", groups: {
      "KINGSTON SA400S37240G": [["Capacidade", "240 GB (223,6 GB no Windows)"], ["Tipo", "SSD"], ["Conexão", "SATA"], ["Saúde (Windows)", "Boa"], ["Vida útil restante", "87%"], ["Tempo ligado", "11.240 horas (cerca de 1.3 anos)"], ["Vezes ligado", "1.926"], ["Erros não corrigidos", "Nenhum"]],
      "ST1000DM010-2EP102": [["Capacidade", "1 TB (931,5 GB no Windows)"], ["Tipo", "HD"], ["Conexão", "SATA"], ["Rotação", "7200 RPM"], ["Saúde (Windows)", "Boa"], ["Tempo ligado", "18.305 horas (cerca de 2.1 anos)"]],
      "Partições": [["C: (Windows)", "87,2 GB livres de 223 GB · 61% usado · NTFS"], ["D: (Jogos)", "312 GB livres de 931,5 GB · 67% usado · NTFS"]],
    }, card: ["KINGSTON SA400S37240G", "240 GB · SSD · SATA · Saúde boa", [["Temperatura", "T", "ssd"]]] },
    { id: "opticas", icon: "disc", name: "Unidades ópticas", groups: {
      "HL-DT-ST DVDRAM GH24NSD1": [["Letra", "E:"], ["Tipo", "DVD Writer"], ["Disco inserido", "Sim"]],
    } },
    { id: "audio", icon: "speaker-volume", name: "Áudio", groups: {
      "Realtek High Definition Audio": [["Fabricante", "Realtek"], ["Estado", "Funcionando"], ["Conexão", "Interna (PCI)"]],
      "Saídas e entradas": [["Alto-falantes (Realtek High Definition Audio)", "Conectado"], ["Microfone (Realtek High Definition Audio)", "Conectado"]],
    } },
    { id: "perifericos", icon: "mouse", name: "Periféricos", groups: {
      "Mouse Gamer USB": [["Tipo", "Mouse"], ["Conexão", "Com fio (USB)"], ["Funções", "movimento e cliques, botões programáveis (macros)"]],
      "Teclado mecânico USB": [["Tipo", "Teclado"], ["Conexão", "Com fio (USB)"], ["Funções", "teclas, teclas de mídia e atalhos"]],
      "Impressoras": [["Microsoft Print to PDF", "Padrão · PORTPROMPT:"]],
      "Bluetooth": [["Fone de ouvido", "Pareado"]],
    } },
    { id: "rede", icon: "network-ethernet", name: "Rede", groups: {
      "Realtek PCIe GbE Family Controller": [["Conexão", "Ethernet"], ["Estado", "Conectado"], ["Velocidade", "1 Gbps"], ["IP", "192.168.0.10"], ["Máscara", "255.255.255.0"], ["Gateway", "192.168.0.1"], ["DNS", "192.168.0.1"], ["DHCP", "Ligado"]],
    } },
    { id: "historico", icon: "thermometer", name: "Histórico" },
  ];
  let current = "resumo";
  const icon = id => `<img src="${sensoraRoot}assets/icons/${pages.find(p => p.id === id).icon}.png" alt="">`;

  // ---------- Conteúdo de cada página ----------
  function summary() {
    const sec = (id, title, lines) => `<div class="sec">${icon(id)}<h3><button type="button" data-go="${id}">${t(title)}</button></h3><span></span><div class="sec-lines">${lines.map(l => `<div>${t(l)}</div>`).join("")}</div></div>`;
    const up = Math.floor((Date.now() - started) / 6e4);
    return sec("sistema", "Sistema operacional", ["Windows 11 Pro · 24H2 · build 26100", `${t("Ligado há")} ${Math.floor(up / 60)} h ${up % 60} min`])
      + sec("processador", "Processador", [`Intel(R) Core(TM) i5-10600K CPU @ 4.10GHz ${T("cpu", "Processador")}`, graph("cpu"), "6 núcleos · 12 threads"].filter(Boolean))
      + sec("memoria", "Memória", ["16 GB DDR4", "2667 MHz · 2 pentes"])
      + sec("placamae", "Placa-mãe", ["ASUSTeK COMPUTER INC. PRIME Z490-P", "BIOS 2403 de 27/10/2021"])
      + sec("video", "Placa de vídeo", ["AOC 24G2W1G5 (1920 × 1080 @ 144 Hz)", `NVIDIA GeForce RTX 2060 (6 GB) ${T("gpu", "Placa de vídeo")}`, graph("gpu")].filter(Boolean))
      + sec("armazenamento", "Armazenamento", [`240 GB KINGSTON SA400S37240G (SATA · SSD) ${T("ssd", "SSD")}`, graph("ssd"), `1 TB ST1000DM010-2EP102 (SATA · HD) ${T("hd", "HD")}`, graph("hd")].filter(Boolean))
      + sec("opticas", "Unidades ópticas", ["HL-DT-ST DVDRAM GH24NSD1"])
      + sec("audio", "Áudio", ["Realtek High Definition Audio"])
      + sec("rede", "Rede", ["Realtek PCIe GbE Family Controller", "Ethernet · 192.168.0.10 · 1 Gbps"]);
  }

  const closed = new Set(["Instruções suportadas"]);
  function detail(page) {
    const groups = Object.entries(page.groups).map(([title, lines]) => {
      const name = title.replace(/^-/, ""), shut = closed.has(name);
      return `<div class="group"><h4><button type="button" data-group="${name.replace(/"/g, "&quot;")}" aria-expanded="${!shut}">${t(name)}</button></h4>${shut ? "" : lines.map(([k, v]) => `<div><span>${t(k)}</span><span>${t(v)}</span></div>`).join("")}</div>`;
    }).join("");
    const card = page.card ? `<div class="card"><h4><img src="${sensoraRoot}assets/icons/thermometer.png" alt="">${t(page.card[0])}<small>${t(page.card[1])}</small></h4>${page.card[2].map(([name, kind, key, text]) =>
      `<div><span>${t(name)}</span><span>${kind === "T" ? T(key, name) : L(key, text)}</span>${kind === "T" ? graph(key) : ""}</div>`).join("")}</div>` : "";
    return `<h3 class="page-title">${icon(page.id)}${t(page.name)}</h3>${groups}${page.id === "rede" ? speed() : ""}${card}`;
  }

  // ---------- Teste de velocidade: só anda até os números do exemplo ----------
  const test = { ping: 9, down: 487, up: 243, progress: 1, status: t("Exemplo: no app, o teste é de verdade.") };
  const speed = () => `<div class="speed"><header><div><h4>${t("Teste de velocidade")}</h4><p id="sp-status">${test.status}</p></div><button type="button" data-speed>${t("Testar de novo")}</button></header>
    <progress max="1" value="${test.progress}" aria-label="${t("Andamento do teste")}"></progress>
    <dl><div><dt>Download</dt><dd id="sp-down">${test.down} Mbps</dd></div><div><dt>Upload</dt><dd id="sp-up">${test.up} Mbps</dd></div><div><dt>${t("Latência (ping)")}</dt><dd id="sp-ping">${test.ping} ms</dd></div></dl></div>`;
  let testing = 0;
  function runSpeed() {
    const start = performance.now(), run = ++testing;
    const tick = () => {
      const done = Math.min(1, (performance.now() - start) / 5000), box = $(".speed");
      if (run !== testing || !box) return;
      const ramp = (from, to) => Math.max(0, Math.min(1, (done - from) / (to - from)));
      const value = (goal, share) => share <= 0 ? "—" : `${Math.round(goal * (1 - (1 - share) ** 3) * (share < 1 ? .94 + Math.random() * .06 : 1))} Mbps`;
      box.querySelector("progress").value = done;
      $("#sp-ping").textContent = done > .1 ? "9 ms" : "—";
      $("#sp-down").textContent = value(487, ramp(.1, .55));
      $("#sp-up").textContent = value(243, ramp(.55, 1));
      $("#sp-status").textContent = done < .1 ? t("Medindo a latência…") : done < .55 ? t("Medindo o download…") : done < 1 ? t("Medindo o upload…") : test.status;
      if (done < 1) setTimeout(tick, 90);
    };
    tick();
  }

  // ---------- Histórico: 12 horas inventadas, com duas partidas ----------
  const series = {
    temp: [["Processador", "#4FC3F7", 43, 67, .012, 1.5], ["Placa de vídeo", "#E57CF5", 40, 73, .01, .7], ["Disco mais quente", "#C8C8C8", 34, 42, .003, .12]],
    load: [["Processador", "#4FC3F7", 8, 45, .2, 9], ["Placa de vídeo", "#E57CF5", 4, 96, .2, 3], ["Memória", "#C8C8C8", 41, 59, .02, .5]],
  };
  const ranges = [[10, "Últimos 10 minutos"], [30, "Últimos 30 minutos"], [60, "Última hora"], [180, "Últimas 3 horas"], [720, "Últimas 12 horas"]];
  const POINTS = 720 * 12;   // um ponto a cada 5 segundos
  const past = { kind: "temp", minutes: 180, data: null };
  function invent() {
    // Quando houve jogo, em minutos atrás.
    const games = [[640, 520], [400, 300], [140, 85], [76, 34]];
    past.data = Object.fromEntries(Object.entries(series).map(([kind, list]) => [kind, list.map(([, , idle, busy, speed, noise]) => {
      let v = idle;
      return Float32Array.from({ length: POINTS }, (_, i) => {
        const ago = (POINTS - i) / 12, goal = games.some(([a, b]) => ago < a && ago > b) ? busy : idle;
        return v = Math.max(1, Math.min(100, v + (goal - v) * speed + (Math.random() - .5) * noise));
      });
    })]));
  }
  function historyPage() {
    const options = (list, value) => list.map(([v, name]) => `<option value="${v}"${v === value ? " selected" : ""}>${t(name)}</option>`).join("");
    return `<div class="history-top"><h3 class="page-title">${icon("historico")}${t("Histórico")}</h3>
      <select data-kind aria-label="${t("O que mostrar")}">${options([["temp", "Temperaturas"], ["load", "Uso"]], past.kind)}</select>
      <select data-minutes aria-label="${t("Período")}">${options(ranges, past.minutes)}</select></div>
      <canvas class="history"></canvas><table class="legend"><tbody></tbody></table>
      <p class="hint">${t("Guarda as últimas 12 horas enquanto o Sensora está aberto, também quando ele fica só na bandeja.")}</p>`;
  }

  // ---------- Desenho ----------
  /** Canvas do tamanho certo pra tela, já na escala. */
  function prepare(canvas) {
    const dpr = devicePixelRatio || 1, w = canvas.clientWidth, h = canvas.clientHeight;
    canvas.width = Math.round(w * dpr); canvas.height = Math.round(h * dpr);
    const g = canvas.getContext("2d");
    g.setTransform(dpr, 0, 0, dpr, 0, 0);
    return { g, w, h };
  }
  const FONT = '11px "Segoe UI", system-ui, sans-serif';

  // Discos esquentam menos que os chips, então têm limites próprios.
  const level = (key, v) => { const [warm, hot] = key === "ssd" || key === "hd" ? [50, 60] : [75, 90]; return v >= hot ? "hot" : v >= warm ? "warm" : ""; };
  const LIT = { "": "#00FF00", warm: "#F2B33D", hot: "#E5484D" };

  /** O quadradinho de 12 × 13 ao lado de cada temperatura, ponto por ponto igual ao do app. */
  function meter(canvas, value) {
    const g = canvas.getContext("2d"), W = 12, H = 13, rows = Math.max(1, Math.round(Math.min(1, value / 100) * 11));
    for (let y = 1; y < H - 1; y++) for (let x = 1; x < W - 1; x++) {
      g.fillStyle = y >= H - 1 - rows ? "#00FF00" : x % 2 === 0 || y % 2 === 0 ? "#003801" : "#007700";
      g.fillRect(x, y, 1, 1);
    }
    g.fillStyle = "#858586"; g.fillRect(0, 0, W, 1); g.fillRect(0, 0, 1, H);
    g.fillStyle = "#DCDCDC"; g.fillRect(0, H - 1, W, 1); g.fillRect(W - 1, 0, 1, H);
  }

  /** O gráfico que abre embaixo da temperatura: medidor alto na esquerda e a linha andando na direita. */
  function drawGraph(canvas, key) {
    const { g, w, h } = prepare(canvas);
    if (w < 120) return;
    const values = sensoraPc.past(key), now = values.at(-1), lit = LIT[level(key, now)], M = 58, x0 = M + 4;
    g.font = FONT;
    g.fillStyle = "#000"; g.fillRect(0, 0, M, h); g.fillRect(x0, 0, w - x0, h);

    const bottom = h - 23, count = Math.floor((bottom - 8) / 3), on = Math.round(count * now / 100);
    for (let i = 0; i < count; i++) {
      g.fillStyle = i < on ? lit : "#004400";
      g.fillRect(15, bottom - (i + 1) * 3, 13, 2); g.fillRect(30, bottom - (i + 1) * 3, 13, 2);
    }
    g.fillStyle = lit; g.textAlign = "center"; g.fillText(temp(now), M / 2, h - 8);

    g.strokeStyle = "#0B6E4F"; g.lineWidth = 1; g.beginPath();
    for (let x = w - 12; x > x0; x -= 12) { g.moveTo(Math.floor(x) + .5, 1); g.lineTo(Math.floor(x) + .5, h - 1); }
    for (let y = 12; y < h; y += 12) { g.moveTo(x0 + 1, y + .5); g.lineTo(w - 1, y + .5); }
    g.stroke();
    g.strokeStyle = "#9A9A9A"; g.strokeRect(.5, .5, M - 1, h - 1); g.strokeRect(x0 + .5, .5, w - x0 - 1, h - 1);

    g.save(); g.beginPath(); g.rect(x0 + 1, 1, w - x0 - 2, h - 2); g.clip();
    g.strokeStyle = lit; g.lineWidth = 1.5; g.beginPath();
    values.forEach((v, i) => g.lineTo(w - 2 - (values.length - 1 - i) * 3, Math.round(h - 2 - v / 100 * (h - 4)) + .5));
    g.stroke(); g.restore();

    const average = values.reduce((a, b) => a + b, 0) / values.length, minutes = Math.floor(values.length / 60);
    const parts = [`${t("mín")} ${temp(Math.min(...values))}`, `${t("média")} ${temp(average)}`, `${t("máx")} ${temp(Math.max(...values))}`, `${t("últimos")} ${minutes} min`];
    g.textAlign = "left";
    while (g.measureText(parts.join("  ·  ")).width > w - x0 - 20) parts.pop();
    const text = parts.join("  ·  ");
    g.fillStyle = "#000"; g.fillRect(x0 + 6, 5, g.measureText(text).width + 8, 17);
    g.fillStyle = "#6FB86F"; g.fillText(text, x0 + 10, 17);
  }

  function drawHistory() {
    const canvas = $(".history");
    if (!canvas) return;
    if (!past.data) invent();
    const { g, w, h } = prepare(canvas), left = 44, top = 8, right = w - 8, bottom = h - 22, isTemp = past.kind === "temp";
    const Y = v => Math.round(bottom - v / 100 * (bottom - top)) + .5;
    g.fillStyle = "#000"; g.fillRect(0, 0, w, h);
    g.font = '10.5px "Segoe UI", system-ui, sans-serif'; g.lineWidth = 1; g.fillStyle = "#6FB86F"; g.textAlign = "right";
    const line = (x1, y1, x2, y2, color, dash = []) => { g.strokeStyle = color; g.setLineDash(dash); g.beginPath(); g.moveTo(x1, y1); g.lineTo(x2, y2); g.stroke(); g.setLineDash([]); };
    for (let v = 0; v <= 100; v += 25) { line(left, Y(v), right, Y(v), "#0B4E38"); g.fillText(isTemp ? temp(v) : `${v} %`, left - 5, Y(v) + 3); }
    if (isTemp) { line(left, Y(50), right, Y(50), "#FFA31A90", [3, 3]); line(left, Y(80), right, Y(80), "#EF444490", [3, 3]); }
    for (let i = 1; i < 6; i++) { const x = Math.round(left + (right - left) * i / 6) + .5; line(x, top, x, bottom, "#0B4E38"); }
    for (let i = 0; i <= 6; i += 2) {
      const at = new Date(Date.now() - past.minutes * 6e4 * (1 - i / 6));
      g.textAlign = i === 0 ? "left" : i === 6 ? "right" : "center";
      g.fillText(i === 6 ? t("agora") : at.toLocaleTimeString("pt-BR", { hour: "2-digit", minute: "2-digit" }), left + (right - left) * i / 6, h - 7);
    }
    g.strokeStyle = "#9A9A9A"; g.strokeRect(left + .5, top + .5, right - left - 1, bottom - top);

    const count = past.minutes * 12, unit = v => isTemp ? temp(v) : `${Math.round(v)} %`, rows = [];
    series[past.kind].forEach(([name, color], s) => {
      const data = past.data[past.kind][s].subarray(POINTS - count), columns = Math.max(2, Math.floor(right - left));
      g.strokeStyle = color; g.lineWidth = 1.6; g.beginPath();
      for (let c = 0; c < columns; c++) {
        // Fica o maior valor de cada coluna, como no app: um pico curto não some.
        const from = Math.floor(c * count / columns), to = Math.max(from + 1, Math.floor((c + 1) * count / columns));
        let v = 0;
        for (let i = from; i < to; i++) v = Math.max(v, data[i]);
        g.lineTo(left + c, bottom - v / 100 * (bottom - top));
      }
      g.stroke();
      let min = 100, max = 0, sum = 0;
      for (const v of data) { min = Math.min(min, v); max = Math.max(max, v); sum += v; }
      rows.push(`<tr><td><i style="background:${color}"></i></td><td>${t(name)}</td><td>${t("mín")} ${unit(min)} · ${t("média")} ${unit(sum / count)} · ${t("máx")} ${unit(max)}</td></tr>`);
    });
    $(".legend tbody").innerHTML = rows.join("");
  }

  /** Atualiza os números e desenhos da página aberta. */
  function paint() {
    for (const button of app.querySelectorAll(".temp")) {
      const key = button.dataset.temp, v = sensoraPc.read(key);
      button.firstChild.textContent = temp(v);
      button.className = `temp ${level(key, v)}`;
      meter(button.lastChild, v);
    }
    for (const el of app.querySelectorAll("[data-load]")) {
      const v = sensoraPc.read(el.dataset.load);
      el.textContent = el.dataset.text.replace("{}", Math.round(v)).replace("{w}", decimal((9 + v * 1.1).toFixed(1)))
        .replace("{gw}", decimal((14 + v * 1.45).toFixed(1))).replace("{fan}", Math.round(780 + v * 9));
    }
    for (const canvas of app.querySelectorAll("[data-graph]")) drawGraph(canvas, canvas.dataset.graph);
  }

  function show(id, keepScroll = false) {
    const page = pages.find(p => p.id === id), box = $(".app-page"), scroll = box.scrollTop;
    app.classList.remove("tray");
    current = id;
    testing++;
    box.innerHTML = id === "resumo" ? summary() : id === "historico" ? historyPage() : detail(page);
    box.scrollTop = keepScroll ? scroll : 0;
    for (const button of app.querySelectorAll(".app-side [data-page]")) button.toggleAttribute("aria-current", button.dataset.page === id);
    paint();
    drawHistory();
  }

  // ---------- Menus ----------
  const checks = {
    celsius: () => !sensoraWidget.fahrenheit, fahrenheit: () => sensoraWidget.fahrenheit,
    light: () => app.classList.contains("light"), dark: () => !app.classList.contains("light"),
    widget: () => !!float,
  };
  const item = (action, name) => `<button type="button" data-do="${action}"${action in checks ? ' aria-pressed="false"' : ""}>${t(name)}</button>`;
  const menus = {
    "Arquivo": item("copy", "Copiar informações do PC") + item("save", "Salvar informações do PC…") + item("close", "Fechar a janela (continua na bandeja)"),
    "Opções": `<span>${t("Temperatura")}</span>` + item("celsius", "Celsius (°C)") + item("fahrenheit", "Fahrenheit (°F)") + `<span>${t("Tema")}</span>` + item("light", "Claro") + item("dark", "Escuro"),
    "Widget": item("widget", "Mostrar o widget na tela") + `<a href="#jogo">${t("Ver o modo jogo")}</a>`,
    "Ajuda": item("update", "Procurar atualizações") + `<a href="${t("versoes.html")}">${t("Novidades de cada versão")}</a><a href="https://github.com/geosegat/sensora">${t("Código no GitHub")}</a><a href="${t("privacidade.html")}">${t("Termos e privacidade")}</a>`,
  };
  const actions = {
    copy: () => toast(t("No seu PC, isto copia a lista completa de peças. É só colar onde quiser.")),
    save: () => toast(t("No seu PC, isto salva a lista completa de peças num arquivo de texto.")),
    update: () => toast(`${t("No app, isto procura uma versão nova. A mais recente é a")} ${version}.`),
    close: () => { app.classList.add("tray"); $("[data-back]").focus({ preventScroll: true }); },
    celsius: () => unit(false), fahrenheit: () => unit(true),
    light: () => app.classList.add("light"), dark: () => app.classList.remove("light"),
    widget: () => float ? closeWidget() : openWidget(),
  };
  function unit(fahrenheit) { sensoraWidget.fahrenheit = fahrenheit; show(current, true); paintWidget(); app.dispatchEvent(new Event("unidade")); }

  function closeMenus() {
    for (const drop of app.querySelectorAll(".app-drop")) drop.hidden = true;
    for (const button of app.querySelectorAll(".app-menu [data-menu]")) button.setAttribute("aria-expanded", "false");
  }
  function openMenu(button) {
    const wasOpen = button.getAttribute("aria-expanded") === "true";
    closeMenus();
    if (wasOpen) return;
    const drop = button.nextElementSibling;
    for (const el of drop.querySelectorAll("[aria-pressed]")) el.setAttribute("aria-pressed", checks[el.dataset.do]());
    drop.hidden = false;
    button.setAttribute("aria-expanded", "true");
  }

  let toastTimer = 0;
  function toast(text) {
    const box = $(".app-toast");
    box.textContent = text;
    box.hidden = false;
    clearTimeout(toastTimer);
    toastTimer = setTimeout(() => box.hidden = true, 6000);
  }

  // ---------- Widget solto na página, arrastável por qualquer ponto ----------
  let float = null;
  const rows = [["Processador", "cpu"], ["Placa de vídeo", "gpu"], ["Uso do processador", "cpuLoad"], ["Memória em uso", "ram"]];
  const place = (x, y) => {
    float.style.left = `${Math.max(4, Math.min(document.documentElement.clientWidth - float.offsetWidth - 4, x))}px`;
    float.style.top = `${Math.max(4, Math.min(innerHeight - float.offsetHeight - 4, y))}px`;
  };
  function paintWidget() {
    if (!float) return;
    const focused = float.contains(document.activeElement) && document.activeElement !== float;
    float.innerHTML = sensoraWidget.card(rows, true);
    if (focused) float.querySelector("button").focus();
  }
  function closeWidget() { float.remove(); float = null; }
  function openWidget() {
    float = document.createElement("div");
    float.className = "widget float";
    float.tabIndex = 0;
    float.setAttribute("role", "group");
    float.setAttribute("aria-label", t("Widget do Sensora. Arraste, ou use as setas, pra mover."));
    document.body.append(float);
    paintWidget();
    place(document.documentElement.clientWidth - 240, innerHeight - 250);
    let grab = null;
    float.addEventListener("pointerdown", e => {
      if (e.target.closest("button")) return;
      const box = float.getBoundingClientRect();
      grab = { x: e.clientX - box.left, y: e.clientY - box.top };
      float.setPointerCapture(e.pointerId);
    });
    float.addEventListener("pointermove", e => { if (grab) place(e.clientX - grab.x, e.clientY - grab.y); });
    for (const end of ["pointerup", "pointercancel"]) float.addEventListener(end, () => grab = null);
    float.addEventListener("click", e => { if (e.target.closest("button")) closeWidget(); });
    float.addEventListener("keydown", e => {
      const move = { ArrowLeft: [-12, 0], ArrowRight: [12, 0], ArrowUp: [0, -12], ArrowDown: [0, 12] }[e.key];
      if (!move) return;
      e.preventDefault();
      const box = float.getBoundingClientRect();
      place(box.left + move[0], box.top + move[1]);
    });
    toast(t("Pronto: o widget está no canto da tela. Pode arrastar por qualquer ponto dele."));
  }
  addEventListener("resize", () => { if (float) { const box = float.getBoundingClientRect(); place(box.left, box.top); } });

  // ---------- Montagem ----------
  app.innerHTML = `
    <div class="app-title"><img src="${sensoraRoot}assets/Sensora-256.png" alt="">Sensora<div>
      <button type="button" data-do="close" aria-label="${t("Minimizar")}"><svg viewBox="0 0 10 10"><path d="M0 5.5h10" stroke="currentColor"/></svg></button>
      <button type="button" data-max aria-label="${t("Maximizar")}"><svg viewBox="0 0 10 10"><rect x=".5" y=".5" width="9" height="9" fill="none" stroke="currentColor"/></svg></button>
      <button type="button" class="x" data-do="close" aria-label="${t("Fechar")}"><svg viewBox="0 0 10 10"><path d="M0 0l10 10M10 0L0 10" stroke="currentColor"/></svg></button></div></div>
    <div class="app-menu">${Object.entries(menus).map(([name, items]) => `<div><button type="button" data-menu aria-expanded="false">${t(name)}</button><div class="app-drop" hidden>${items}</div></div>`).join("")}</div>
    <div class="app-side">${pages.map(p => `<button type="button" data-page="${p.id}" title="${t(p.name)}"><img src="${sensoraRoot}assets/icons/${p.icon}.png" alt=""><span>${t(p.name)}</span></button>`).join("")}
      <p>${t("Versão")} ${version}<br><button type="button" data-do="update">${t("Procurar atualizações")}</button></p></div>
    <div class="app-page" tabindex="0" role="region" aria-label="${t("Página do Sensora")}"></div>
    <p class="app-toast" role="status" hidden></p>
    <div class="app-tray"><p>${t("O Sensora continua aberto. A temperatura fica no ícone perto do relógio.")}</p><button type="button" data-back>${t("Abrir de novo")}</button></div>`;

  app.addEventListener("click", e => {
    const el = e.target.closest("button, a");
    if (!el?.hasAttribute("data-menu")) closeMenus();
    if (!el) return;
    const { page, go, group, temp: key } = el.dataset, action = el.dataset.do;
    if (el.hasAttribute("data-menu")) openMenu(el);
    else if (action) actions[action]();
    else if (page || go) show(page || go);
    else if (group) { closed.has(group) ? closed.delete(group) : closed.add(group); show(current, true); $(`[data-group="${CSS.escape(group)}"]`)?.focus({ preventScroll: true }); }
    else if (key) { open.has(key) ? open.delete(key) : open.add(key); show(current, true); $(`[data-temp="${CSS.escape(key)}"]`)?.focus({ preventScroll: true }); }
    else if (el.hasAttribute("data-speed")) runSpeed();
    else if (el.hasAttribute("data-max")) { app.closest(".stage").classList.toggle("wide"); paint(); drawHistory(); }
    else if (el.hasAttribute("data-back")) show(current, true);
  });
  app.addEventListener("change", e => {
    if (e.target.hasAttribute("data-kind")) past.kind = e.target.value;
    if (e.target.hasAttribute("data-minutes")) past.minutes = Number(e.target.value);
    drawHistory();
  });
  document.addEventListener("click", e => { if (!app.contains(e.target)) closeMenus(); });
  app.addEventListener("keydown", e => {
    if (e.key !== "Escape") return;
    const button = $('[data-menu][aria-expanded="true"]');
    closeMenus();
    button?.focus();
  });

  show("resumo");
  new ResizeObserver(() => { paint(); drawHistory(); }).observe($(".app-page"));
  /** Redesenha tudo o que mostra leituras. */
  const refresh = () => { paint(); paintWidget(); };

  return { refresh, reopen: () => { if (app.classList.contains("tray")) show(current, true); } };
})();
