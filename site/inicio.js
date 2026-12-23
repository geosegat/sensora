// A página inicial: o S, o widget por cima do jogo e a versão mais nova.
{
  const t = sensoraT;
  const $ = id => document.getElementById(id);
  const calm = matchMedia("(prefers-reduced-motion: reduce)").matches;

  // ---------- O S e o widget acompanham o PC de exemplo ----------
  /** Quanto do S fica vazio, em %, com as mesmas faixas do ícone do app: verde até 50, laranja até 80, vermelho daí pra cima. */
  const empty = c => 100 * (1 - Math.max(.1, Math.min(1, c < 50 ? c / 150 : c < 80 ? (1 + (c - 50) / 30) / 3 : (2 + (c - 80) / 20) / 3)));
  const scene = sensoraScene($("scene"), calm);
  let look = "lines";
  function paint() {
    const c = sensoraPc.average(), fps = scene && scene.fps;
    $("s").style.setProperty("--empty", empty(c) + "%");
    $("degrees").textContent = sensoraWidget.temp(c);

    if (look === "card") {
      $("osd").innerHTML = `<div class="widget">${sensoraWidget.card([["FPS", "fps", fps], ["Processador", "cpu"], ["Placa de vídeo", "gpu"], ["Memória em uso", "ram"]])}</div>`;
      return;
    }
    const cell = (x, y, [text, color], anchor = "end") => `<text x="${x}" y="${y}" fill="${color}" text-anchor="${anchor}">${text}</text>`;
    $("osd").innerHTML = `<svg viewBox="-3 0 166 84">${sensoraWidget.lines(fps).map(([name, first, second], i) => {
      const y = 15 + i * 21;
      return cell(0, y, [name, "#5CC8FF"], "start") + (first ? cell(92, y, first) : "") + (second ? cell(158, y, second) : "");
    }).join("")}</svg>`;
  }
  function tick() { sensoraPc.step(); sensoraDemo.refresh(); paint(); }
  // O S começa vazio e enche assim que a página aparece.
  requestAnimationFrame(() => requestAnimationFrame(paint));
  if (!calm) setInterval(() => { if (!document.hidden) tick(); }, 1000);

  $("modes").addEventListener("change", e => {
    sensoraPc.mode = Number(e.target.value);
    if (calm) { sensoraPc.jump(); sensoraDemo.refresh(); paint(); } else tick();
  });
  $("s").addEventListener("click", () => sensoraDemo.reopen());   // como clicar no ícone da bandeja
  $("app").addEventListener("unidade", paint);
  $("looks").addEventListener("change", e => { look = e.target.value; paint(); });

  // ---------- Versão mais nova ----------
  $("ver").textContent = `${t("Versão")} ${sensoraVersions[0].v}`;
}
