// Idioma e tema do site. Carrega no <head> de todas as páginas, antes de aparecer qualquer coisa, pra tela não piscar.

// ---------- Idioma ----------
// As páginas em inglês ficam em /en/. Os textos feitos em JavaScript são escritos em português e trocados pela
// lista de en/palavras.js, que só as páginas em inglês carregam.
const sensoraEnglish = document.documentElement.lang === "en";
const sensoraRoot = sensoraEnglish ? "../" : "";
const sensoraT = text => sensoraEnglish ? sensoraWords[text] ?? text : text;

// ---------- Tema ----------
// Segue o tema do aparelho até a pessoa escolher um. A escolha fica só no navegador dela.
{
  const root = document.documentElement, system = matchMedia("(prefers-color-scheme: dark)");
  const saved = () => { try { return localStorage.getItem("tema"); } catch { return null; } };
  const button = () => document.querySelector(".theme");
  const apply = () => {
    const dark = (saved() ?? (system.matches ? "dark" : "light")) === "dark";
    root.dataset.theme = dark ? "dark" : "light";
    button()?.setAttribute("aria-pressed", dark);
  };
  apply();
  system.addEventListener("change", apply);
  addEventListener("storage", apply);   // outra aba do site trocou

  addEventListener("DOMContentLoaded", () => {
    apply();
    addEventListener("click", e => {
      if (!button()) return;
      const box = button().getBoundingClientRect();
      // No meio da troca o navegador entrega os cliques à página, não ao botão: aí vale o lugar do clique.
      const over = e.target === root && e.clientX >= box.left && e.clientX <= box.right && e.clientY >= box.top && e.clientY <= box.bottom;
      if (!over && !button().contains(e.target)) return;

      const change = () => {
        const next = root.dataset.theme === "dark" ? "light" : "dark";
        try { localStorage.setItem("tema", next); } catch { /* sem armazenamento: vale só nesta página */ }
        apply();
        root.dataset.theme = next;
        button().setAttribute("aria-pressed", next === "dark");
      };
      if (!document.startViewTransition || matchMedia("(prefers-reduced-motion: reduce)").matches) return change();

      // O tema novo abre num círculo a partir do clique, até o canto mais longe da tela (o desenho está no base.css).
      // Pelo teclado não há ponto de clique: sai do meio do botão.
      const x = e.detail ? e.clientX : box.left + box.width / 2, y = e.detail ? e.clientY : box.top + box.height / 2;
      root.style.setProperty("--x", `${x}px`);
      root.style.setProperty("--y", `${y}px`);
      root.style.setProperty("--reach", `${Math.ceil(Math.hypot(Math.max(x, innerWidth - x), Math.max(y, innerHeight - y)))}px`);
      document.startViewTransition(change).ready.catch(() => {});   // outro clique no meio: a troca nova assume
    });
  });
}
