(() => {
  'use strict';
  const root = document.documentElement;
  const system = matchMedia('(prefers-color-scheme: dark)');
  const button = document.getElementById('theme');
  let chosen;
  try { chosen = localStorage.getItem('sdvg-site-theme'); } catch {}
  function paint() {
    const dark = chosen ? chosen === 'dark' : system.matches;
    root.dataset.theme = dark ? 'dark' : 'light';
    button.setAttribute('aria-pressed',String(dark));
    button.title = dark ? 'Включить светлую тему' : 'Включить тёмную тему';
  }
  button.addEventListener('click', () => {
    chosen = root.dataset.theme === 'dark' ? 'light' : 'dark';
    try { localStorage.setItem('sdvg-site-theme',chosen); } catch {}
    paint();
  });
  system.addEventListener('change', paint);
  paint();
  button.hidden = false;
})();
