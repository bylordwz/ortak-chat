'use strict';
(() => {
  const stage = document.getElementById('stage');
  let cfg = { theme: 'gece', size: 21, opacity: 92, font: 'default', avatar: true, badges: true, media: true };
  let current = null;
  function render() {
    stage.dataset.theme = cfg.theme || 'gece';
    stage.style.setProperty('--size', Math.max(16, (cfg.size || 19) + 2) + 'px');
    stage.style.setProperty('--alpha', Math.max(0.5, (cfg.opacity || 88) / 100));
    const stack = window.OrtakRender?.fontStacks?.[cfg.font || 'default'] || '';
    if (stack) stage.style.setProperty('--font', stack);
    else stage.style.removeProperty('--font');
    stage.replaceChildren();
    if (!current || !window.OrtakRender?.row || (current.kind==='gift'&&cfg.gifts===false) || (cfg.source&&cfg.source!=='all'&&cfg.source!==current.platform)) return;
    const card = window.OrtakRender.row(current, cfg, true);
    card.classList.add('spotlight');
    const label=document.createElement('div');
    label.className='pin-label';label.textContent='📌 SABİTLENDİ';
    card.querySelector('.copy').prepend(label);
    stage.append(card);
  }
  const ev = new EventSource('/events');
  ev.onmessage = ({ data }) => {
    const m = JSON.parse(data);
    if (m.type === 'init') { cfg = m.style || cfg; current = m.highlighted || null; render(); }
    else if (m.type === 'style') { cfg = m.value || cfg; render(); }
    else if (m.type === 'highlight') { current = m.value || null; render(); }
    else if (m.type === 'clear') { current = null; render(); }
  };
  ev.onerror = () => { current = null; render(); };
})();
