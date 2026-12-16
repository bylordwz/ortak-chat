'use strict';
(() => {
  const stage = document.getElementById('stage');
  let poll = { active: false, question: '', options: [], total: 0 };
  const el = (tag, cls, txt) => { const n = document.createElement(tag); if (cls) n.className = cls; if (txt !== undefined) n.textContent = txt; return n; };

  function render() {
    stage.replaceChildren();
    if (!poll || (!poll.active && (!poll.options || !poll.options.length))) return;
    if (!poll.question || !Array.isArray(poll.options) || !poll.options.length) return;
    const box = el('section', 'poll-box');
    box.append(el('div', 'poll-q', poll.question));
    const total = Math.max(0, Number(poll.total) || 0);
    poll.options.forEach((opt, idx) => {
      const cnt = Number(opt.count) || 0;
      const pct = total > 0 ? Math.round((cnt * 100) / total) : 0;
      const row = el('div', 'poll-opt');
      const fill = el('div', 'poll-fill');
      fill.style.width = pct + '%';
      const lbl = el('div', 'poll-lbl');
      lbl.append(el('b', '', '!' + (idx + 1)), document.createTextNode(opt.label));
      const stat = el('div', 'poll-cnt', pct + '% (' + cnt + ')');
      row.append(fill, lbl, stat);
      box.append(row);
    });
    const foot = el('div', 'poll-foot');
    foot.append(el('span', '', poll.active ? 'Oy vermek için !1, !2… yaz' : 'Anket kapandı'), el('span', '', total + ' oy'));
    box.append(foot);
    stage.append(box);
  }

  const ev = new EventSource('/events');
  ev.onmessage = ({ data }) => {
    const m = JSON.parse(data);
    if (m.type === 'init' && m.poll) { poll = m.poll; render(); }
    else if (m.type === 'poll') { poll = m.value || poll; render(); }
    else if (m.type === 'clear') { render(); }
  };
  ev.onerror = () => stage.replaceChildren();
})();
