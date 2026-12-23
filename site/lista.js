// A lista da página de versões, no idioma da página.
{
  const icon = '<svg viewBox="0 0 16 16" fill="none" stroke="currentColor" stroke-width="1.8" aria-hidden="true"><path d="M8 1v10M3.5 6.8 8 11.2l4.5-4.4M1.5 15h13"/></svg>';
  const releases = "https://github.com/geosegat/sensora/releases";
  const iso = d => d.split("/").reverse().join("-");
  const day = d => sensoraEnglish ? new Date(`${iso(d)}T12:00`).toLocaleDateString("en-US", { dateStyle: "medium" }) : d;

  document.getElementById("list").innerHTML = sensoraVersions.map((r, i) => {
    const text = sensoraEnglish ? r.en ?? r : r;
    return `
    <article class="figure${i ? " old" : ""}" id="v${r.v}">
      <div class="note">
        <p class="number">${r.v}</p>
        <time datetime="${iso(r.date)}">${day(r.date)}</time>
        ${i === 0
          ? `<a class="btn" href="${releases}/latest/download/Sensora-win-Setup.exe">${icon}${sensoraEnglish ? "Download" : "Baixar a"} ${r.v}</a>`
          : `<a href="${releases}/download/v${r.v}/Sensora-win-Setup.exe">${sensoraEnglish ? `${r.v} installer` : `Instalador da ${r.v}`}</a>`}
      </div>
      <div class="facts">
        <div><h2>${text.title}</h2><p class="why">${text.why}</p></div>
        <ul>${text.changes.map(c => `<li>${c}</li>`).join("")}</ul>
      </div>
    </article>`;
  }).join("");
}
