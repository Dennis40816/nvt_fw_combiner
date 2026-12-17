// Appended to the output-layout mock by scripts/design_parity.py. Writes the rendered
// card as the flat element list that the UiSmoke design-parity test also writes.
(() => {
  const still = document.createElement('style');
  still.textContent = '*,*::before,*::after{animation:none!important;transition:none!important}';
  document.head.appendChild(still);
  scrollTo(0, 0);
  const card = document.querySelector('.card');
  const origin = card.getBoundingClientRect();
  const round = v => Math.round(v * 10) / 10;
  const box = r => [round(r.left - origin.left), round(r.top - origin.top), round(r.width), round(r.height)];
  const radius = s => ['TopLeft', 'TopRight', 'BottomRight', 'BottomLeft']
    .map(c => parseFloat(s['border' + c + 'Radius']) || 0);
  const ring = s => {
    let width = parseFloat(s.borderTopStyle === 'none' ? 0 : s.borderTopWidth) || 0;
    for (const shadow of s.boxShadow.split(/,(?![^(]*\))/)) {
      const n = (shadow.replace(/(rgba?|color)\([^)]*\)/g, '').match(/-?[\d.]+px/g) || []).map(parseFloat);
      if (n.length === 4 && n[0] === 0 && n[1] === 0 && n[2] === 0 && n[3] > 0) { width = Math.max(width, n[3]); }
    }
    return width;
  };
  // The drop shadow's reach: offset, Gaussian sigma (CSS: blur / 2) and alpha percent. Empty when there is none.
  const reach = s => {
    for (const shadow of s.boxShadow.split(/,(?![^(]*\))/)) {
      const n = (shadow.replace(/(rgba?|color)\([^)]*\)/g, '').match(/-?[\d.]+px/g) || []).map(parseFloat);
      if (n.length >= 3 && n[2] > 0 && !shadow.includes('inset')) {
        const c = (shadow.match(/rgba?\(([^)]*)\)/) || [, ''])[1].split(',').map(Number);
        return [n[1], n[2] / 2, Math.round((c.length === 4 ? c[3] : 1) * 100)];
      }
    }
    return [];
  };
  // Segoe UI has no Medium face; Edge draws weight 500 with Segoe UI Semibold.
  const weight = s => { const w = parseInt(s.fontWeight, 10); return w === 500 ? 600 : w; };
  const rgba = v => { const n = (v.match(/[\d.]+/g) || []).map(Number); return n.length === 3 ? [...n, 1] : n; };
  // A line the eye can find: it exists and its colour is more than a few steps from the surface under it.
  const visibleLine = s => {
    const line = rgba(s.borderTopColor), under = rgba(s.backgroundColor);
    return (parseFloat(s.borderTopWidth) || 0) > 0 && line[3] > 0
      && [0, 1, 2].some(i => Math.abs(line[i] - under[i]) > 12);
  };
  // The corners a borderless list shows: a row with its own surface paints over the list's radius.
  const corners = rowsEl => {
    const rs = getComputedStyle(rowsEl);
    const shown = (item, side) => {
      const s = getComputedStyle(item.firstElementChild);
      const paints = !item.classList.contains('open') && rgba(s.backgroundColor)[3] > 0;
      return parseFloat((paints ? s : rs)['border' + side + 'Radius']) || 0;
    };
    return [shown(rowsEl.firstElementChild, 'TopLeft'), shown(rowsEl.lastElementChild, 'BottomLeft')];
  };
  const out = [];
  const text = (kind, el, node) => {
    const range = document.createRange();
    if (node) { range.selectNode(node); } else { range.selectNodeContents(el); }
    const r = range.getBoundingClientRect(), s = getComputedStyle(el);
    const line = parseFloat(s.lineHeight) || r.height;
    out.push({ kind, text: (node || el).textContent.trim(), weight: weight(s),
      bounds: box({ left: r.left, top: r.top + (r.height - line) / 2, width: r.width, height: line }) });
  };
  out.push({ kind: 'card', bounds: box(origin), border: ring(getComputedStyle(card)), radius: radius(getComputedStyle(card)) });
  text('title', card.querySelector('.head h1'));
  text('total', card.querySelector('.total'));
  text('device', card.querySelector('#device'));
  const seg = card.querySelector('#group');
  if (!seg.hidden) {
    out.push({ kind: 'switch', bounds: box(seg.getBoundingClientRect()), radius: radius(getComputedStyle(seg)) });
    for (const b of seg.querySelectorAll('button')) {
      const s = getComputedStyle(b);
      out.push({ kind: 'switch-item', text: b.textContent.trim(), weight: weight(s), bounds: box(b.getBoundingClientRect()),
        border: ring(s), radius: radius(s), selected: b.getAttribute('aria-pressed') === 'true' });
    }
  }
  const bar = el => {
    out.push({ kind: 'bar', bounds: box(el.getBoundingClientRect()) });
    for (const part of el.children) {
      const s = getComputedStyle(part), label = part.firstElementChild;
      const hatch = part.classList.contains('un');
      const shown = !hatch && getComputedStyle(label).visibility !== 'hidden';
      const item = { kind: 'part', text: shown ? label.textContent : '', hatch,
        dimmed: getComputedStyle(part, '::after').content !== 'none',
        bounds: box(part.getBoundingClientRect()), border: ring(s), radius: radius(s),
        separator: parseFloat(s.borderRightWidth) || 0, shadow: reach(s) };
      if (hatch) {
        const m = s.backgroundImage.match(/repeating-linear-gradient\(([\d.]+)deg/);
        const stops = [...s.backgroundImage.matchAll(/([\d.]+)px/g)].map(x => parseFloat(x[1]));
        item.hatchAngle = m ? parseFloat(m[1]) : null;
        item.hatchFill = m ? 'repeating-gradient' : null;
        item.hatchLine = stops.length > 1 ? stops[1] : null;
        item.hatchPeriod = stops.length ? stops[stops.length - 1] : null;
      }
      if (shown) { item.weight = weight(s); }
      out.push(item);
    }
  };
  const facts = list => {
    for (const el of list.children) { text(el.tagName === 'DT' ? 'fact-label' : 'fact-value', el); }
  };
  const level = (barEl, rowsEl) => {
    bar(barEl);
    const rs = getComputedStyle(rowsEl);
    const rows = { kind: 'rows', bounds: box(rowsEl.getBoundingClientRect()), border: parseFloat(rs.borderTopWidth) || 0, radius: radius(rs) };
    if (!rows.border) { rows.corners = corners(rowsEl); }
    out.push(rows);
    for (const item of rowsEl.children) {
      const row = item.firstElementChild, is = getComputedStyle(item), s = getComputedStyle(row);
      const open = item.classList.contains('open');
      if (open) {
        out.push({ kind: 'open-frame', bounds: box(item.getBoundingClientRect()), border: ring(is), radius: radius(is),
          shadow: reach(is) });
      }
      // A row without a surface of its own shows the corners of the borderless list around it.
      const bare = !rows.border && !open && rgba(s.backgroundColor)[3] === 0;
      out.push({ kind: 'row', bounds: box(row.getBoundingClientRect()),
        radius: bare ? radius(s).map(v => v && rows.radius[0]) : radius(s),
        dimmed: getComputedStyle(row, '::after').content !== 'none',
        separator: open ? 0 : parseFloat(is.borderTopWidth) || 0 });
      const pill = row.querySelector('i');
      out.push({ kind: 'pill', bounds: box(pill.getBoundingClientRect()), radius: radius(getComputedStyle(pill)) });
      const name = row.querySelector('.name'), len = row.querySelector('.len');
      text('name', name, name.firstChild);
      text('address', name.querySelector('small'));
      text('length', len, len.firstChild);
      text('kib', len.querySelector('small'));
      const c = row.querySelector('em').getBoundingClientRect();
      out.push({ kind: 'chevron', open,
        bounds: box({ left: c.left + c.width / 2 - 6, top: c.top + c.height / 2 - 8, width: 12, height: 16 }) });
      const body = row.nextElementSibling;
      if (body) {
        out.push({ kind: 'body', bounds: box(body.getBoundingClientRect()), topLine: visibleLine(getComputedStyle(body)) });
        for (const li of body.querySelectorAll(':scope > .ranges > li')) { text('range', li); }
        const list = body.querySelector(':scope > .facts');
        if (list) { facts(list); }
        const sub = body.querySelector(':scope > .bar');
        if (sub) { level(sub, body.querySelector(':scope > .rows')); }
      }
    }
  };
  const tree = card.querySelector('#tree');
  level(tree.querySelector(':scope > .bar'), tree.querySelector(':scope > .rows'));
  const legend = card.querySelector('#legend');
  if (!legend.hidden) { text('legend', legend); }
  const problems = card.querySelector('#problems');
  const p = problems.getBoundingClientRect();
  out.push({ kind: 'divider', bounds: box({ left: p.left, top: p.top, width: p.width, height: 1 }) });
  text('problems', problems.firstElementChild);
  const pre = document.createElement('pre');
  pre.id = 'design-parity';
  pre.textContent = JSON.stringify(out);
  document.body.appendChild(pre);
})();
