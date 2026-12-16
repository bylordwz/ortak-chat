'use strict';
(() => {
  const stage = document.getElementById('stage');
  const query = new URLSearchParams(location.search);
  const withSound = query.get('sound') !== '0';
  let cfg = { theme: 'gece', size: 22, opacity: 94, font: 'default', avatar: true, badges: true, media: true };
  const queue = [];
  let showing = false, timer = null;

  function playChime() {
    if (!withSound) return;
    try {
      const Ctx = window.AudioContext || window.webkitAudioContext;
      if (!Ctx) return;
      const ctx = new Ctx();
      const now = ctx.currentTime;
      for (const [freq, start, dur] of [[587.33, 0, 0.14], [880, 0.11, 0.25]]) {
        const osc = ctx.createOscillator(), gain = ctx.createGain();
        osc.type = 'sine';
        osc.frequency.setValueAtTime(freq, now + start);
        gain.gain.setValueAtTime(0.001, now + start);
        gain.gain.exponentialRampToValueAtTime(0.14, now + start + 0.02);
        gain.gain.exponentialRampToValueAtTime(0.001, now + start + dur);
        osc.connect(gain); gain.connect(ctx.destination);
        osc.start(now + start); osc.stop(now + start + dur);
      }
      setTimeout(() => ctx.close().catch(() => {}), 700);
    } catch {}
  }

  function applyTheme() {
    stage.dataset.theme = cfg.theme || 'gece';
    stage.style.setProperty('--size', Math.max(18, (cfg.size || 19) + 3) + 'px');
    stage.style.setProperty('--alpha', Math.max(0.65, (cfg.opacity || 88) / 100));
    const stack = window.OrtakRender?.fontStacks?.[cfg.font || 'default'] || '';
    if (stack) stage.style.setProperty('--font', stack);
    else stage.style.removeProperty('--font');
  }

  function next() {
    clearTimeout(timer);
    if (!queue.length) { showing = false; stage.replaceChildren(); return; }
    showing = true;
    const item = queue.shift();
    applyTheme();
    stage.replaceChildren();
    if (window.OrtakRender?.row) {
      const card = window.OrtakRender.row(item, cfg, true);
      card.classList.add('alert-card');
      stage.append(card);
      playChime();
    }
    timer = setTimeout(next, 4800);
  }

  const ev = new EventSource('/events');
  ev.onmessage = ({ data }) => {
    const m = JSON.parse(data);
    if (m.type === 'init') { cfg = m.style || cfg; applyTheme(); }
    else if (m.type === 'style') { cfg = m.value || cfg; applyTheme(); }
    else if (m.type === 'alert' && m.value) {
      queue.push(m.value);
      if (queue.length > 20) queue.shift();
      if (!showing) next();
    } else if (m.type === 'clear') {
      queue.length = 0; clearTimeout(timer); showing = false; stage.replaceChildren();
    }
  };
  ev.onerror = () => { queue.length = 0; clearTimeout(timer); showing = false; stage.replaceChildren(); };
})();
