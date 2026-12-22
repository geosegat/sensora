// Versão mais recente e total de downloads do instalador, direto do GitHub. null se o GitHub não responder.
const sensoraReleases = (async () => {
  try {
    const all = [];
    for (let page = 1; ; page++) {
      const r = await fetch(`https://api.github.com/repos/geosegat/sensora/releases?per_page=100&page=${page}`);
      if (!r.ok) return null;
      const list = await r.json();
      all.push(...list);
      if (list.length < 100) break;
    }
    const published = all.filter(r => !r.draft && !r.prerelease);
    if (!published.length) return null;
    const downloads = published.flatMap(r => r.assets)
      .filter(a => a.name === "Sensora-win-Setup.exe")
      .reduce((sum, a) => sum + a.download_count, 0);
    return { latest: published[0], downloads };
  } catch {
    return null;
  }
})();
