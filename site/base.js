// Idioma e tema do site. Carrega no <head> de todas as páginas, antes de aparecer qualquer coisa, pra tela não piscar.

// ---------- Idioma ----------
// As páginas em inglês ficam em /en/. Os textos feitos em JavaScript são escritos em português e trocados pela
// lista de en/palavras.js, que só as páginas em inglês carregam.
const sensoraEnglish = document.documentElement.lang === "en";
const sensoraRoot = sensoraEnglish ? "../" : "";
const sensoraT = text => sensoraEnglish ? sensoraWords[text] ?? text : text;

// ---------- Tema ----------
// Abre no claro, até a pessoa escolher o escuro. A escolha fica só no navegador dela.
{
  const root = document.documentElement;
  const button = () => document.querySelector(".theme");
  const show = theme => {
    root.dataset.theme = theme;
    button()?.setAttribute("aria-pressed", theme === "dark");
  };
  const apply = () => {
    let saved = null;
    try { saved = localStorage.getItem("tema"); } catch { /* sem armazenamento: fica no claro */ }
    show(saved === "dark" ? "dark" : "light");
  };
  apply();
  addEventListener("storage", apply);   // outra aba do site trocou

  addEventListener("DOMContentLoaded", () => {
    apply();
    button()?.addEventListener("click", () => {
      const next = root.dataset.theme === "dark" ? "light" : "dark";
      try { localStorage.setItem("tema", next); } catch { /* sem armazenamento: vale só nesta página */ }
      if (!document.startViewTransition || matchMedia("(prefers-reduced-motion: reduce)").matches) return show(next);
      document.startViewTransition(() => show(next)).ready.catch(() => {});   // outro clique no meio: a troca nova assume
    });
  });
}
