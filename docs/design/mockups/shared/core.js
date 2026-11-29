/*
 * Demo-Logik der UI-Mockups (docs/design/UI_ALTERNATIVEN.md).
 *
 * KEIN Produktivcode und keine Spielregeln: Die Datei erzeugt einen festen Spielstand (Seed), zeichnet die Karte aus
 * data/maps/classic/map.json und spielt die Zustände der Oberfläche durch. Alle drei Entwürfe benutzen dieselbe Datei
 * und dasselbe Markup; sie unterscheiden sich nur in Layout-HTML, CSS und window.MOCKUP. Genau so ist die Umsetzung
 * gedacht: Die Angular-Logik bleibt, Templates und SCSS ändern sich.
 *
 * Zustandsklassen, die das CSS der Entwürfe gestaltet (Vertrag, siehe Spezifikation §4):
 *   .territory.can-act | .is-source | .is-target | .hit | .conquered      .map.has-hints
 *   .badge.bump                                                           text.float.plus | .minus
 *   .attack-arrow | .move-arrow                                           .die.rolling | .win | .lose
 *   .banner.show   .log li.new   .card.chosen   .player.active | .eliminated
 */
(() => {
  'use strict';

  const CFG = Object.assign(
    {
      mapUrl: '../../../data/maps/classic/map.json',
      colors: {},
      rollMs: 900,
      seaDecor: '',
      defs: '',
      continentLabels: false,
      viewBox: '0 0 1920 1080',
    },
    window.MOCKUP || {},
  );

  const SYMBOLS = ['●', '▲', '■', '◆', '★', '✚'];
  const PATTERNS = [null, 'stripes', 'dots', 'cross', 'grid', 'wave'];
  const COLOR_NAMES = { 1: 'gelb', 2: 'rot', 3: 'grün', 4: 'blau', 5: 'schwarz', 6: 'rosa' };
  const PHASES = [
    ['reinforce', 'Verstärken'],
    ['attack', 'Angreifen'],
    ['fortify', 'Bewegen'],
  ];
  const PHASE_TITLE = {
    reinforce: 'Verstärken',
    attack: 'Angreifen',
    occupy: 'Nachrücken',
    fortify: 'Bewegen',
    gameOver: 'Partie beendet',
  };
  const CARD = { infantry: 'Infanterie', cavalry: 'Kavallerie', artillery: 'Artillerie', joker: 'Joker' };
  const ICON = {
    land: '<path d="M5 21V3h2v1h11l-2.5 4L18 12H7v9z"/>',
    army: '<circle cx="12" cy="6" r="3.6"/><path d="M5.5 21c0-6.5 2.6-9.5 6.5-9.5s6.5 3 6.5 9.5z"/>',
    card: '<rect x="6" y="3" width="12" height="18" rx="2"/>',
    infantry: '<circle cx="12" cy="6" r="3.6"/><path d="M5.5 21c0-6.5 2.6-9.5 6.5-9.5s6.5 3 6.5 9.5z"/>',
    cavalry: '<path d="M6.5 21h11.5c0-5.5-1.2-8.6-3.4-11.6L15.6 4l-3.9 1.4C8.5 6.3 5.6 9 4.6 13l3 1.2 2.2-2.2c.1 3.3-2 5.4-3.3 9z"/>',
    artillery: '<path d="M2.5 12.500l14-6.5 2 4.3-14 6.500z"/><circle cx="10" cy="17" r="4"/><circle cx="10" cy="17" r="1.3" fill="var(--icon-hole, #fff)"/>',
    joker: '<path d="M12 2.500l2.8 6 6.5.7-4.9 4.4 1.4 6.4-5.8-3.3-5.8 3.3 1.4-6.4-4.9-4.4 6.5-.700z"/>',
  };
  const icon = (name) => `<svg class="icon" viewBox="0 0 24 24" aria-hidden="true">${ICON[name]}</svg>`;

  const $ = (s, r = document) => r.querySelector(s);
  const $$ = (s, r = document) => [...r.querySelectorAll(s)];
  const slot = (n) => $(`[data-slot="${n}"]`);
  const fill = (n, html) => {
    const el = slot(n);
    if (el) el.innerHTML = html;
    return el;
  };
  const SVG = 'http://www.w3.org/2000/svg';
  const svgEl = (tag, attrs = {}, cls) => {
    const el = document.createElementNS(SVG, tag);
    for (const [k, v] of Object.entries(attrs)) el.setAttribute(k, v);
    if (cls) el.setAttribute('class', cls);
    return el;
  };
  const calm = () =>
    document.documentElement.classList.contains('calm') ||
    matchMedia('(prefers-reduced-motion: reduce)').matches;
  const wait = (ms) => new Promise((r) => setTimeout(r, calm() ? 0 : ms));

  /* Fester Seed: jeder Aufruf zeigt denselben Spielstand */
  let seed = 20261116;
  const rng = () => {
    seed |= 0;
    seed = (seed + 0x6d2b79f5) | 0;
    let t = Math.imul(seed ^ (seed >>> 15), 1 | seed);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
  const pick = (list) => list[Math.floor(rng() * list.length)];

  let map, names, pos, neighbors;
  const S = {
    screen: 'game',
    phase: 'reinforce',
    turn: 7,
    current: 0,
    quota: 5,
    count: 1,
    dice: 3,
    source: null,
    target: null,
    focus: null,
    aiToMove: false,
    winner: null,
    chosen: [],
    battle: null,
    log: [],
    players: [
      { id: 0, name: 'Anna', colorId: 2, kind: 'human', missionId: 4 },
      { id: 1, name: 'Ben', colorId: 4, kind: 'human', missionId: 1 },
      { id: 2, name: 'Clara', colorId: 1, kind: 'human', missionId: 9 },
      { id: 3, name: 'Dora', colorId: 5, kind: 'ai', missionId: 2 },
      { id: 4, name: 'Emil', colorId: 3, kind: 'ai', missionId: 3 },
    ],
    terr: {},
    hands: {},
  };
  const color = (p) => CFG.colors[p.colorId] || '#888';
  const onColor = (hex) => {
    const n = parseInt(hex.slice(1), 16);
    const l = (0.2126 * (n >> 16) + 0.7152 * ((n >> 8) & 255) + 0.0722 * (n & 255)) / 255;
    return l > 0.55 ? '#111' : '#fff';
  };
  const me = () => S.players[S.current];
  const owned = (pid) => Object.keys(S.terr).filter((id) => S.terr[id].owner === pid);
  const land = (id) => names.territories[id];
  const cardSymbol = (id) =>
    id.startsWith('joker') ? 'joker' : map.logic.territories.find((t) => t.id === id).card;

  /* ---------- Spielstand ---------- */
  function initState() {
    const ids = map.logic.territories.map((t) => t.id);
    const dist = (a, b) => Math.hypot(pos[a][0] - pos[b][0], pos[a][1] - pos[b][1]);
    const seeds = [pick(ids)];
    while (seeds.length < S.players.length) {
      seeds.push(
        ids
          .filter((id) => !seeds.includes(id))
          .sort((a, b) => Math.min(...seeds.map((s) => dist(b, s))) - Math.min(...seeds.map((s) => dist(a, s))))[0],
      );
    }
    const free = new Set(ids);
    seeds.forEach((id, i) => {
      S.terr[id] = { owner: i, armies: 3 };
      free.delete(id);
    });
    for (let i = 0; free.size > 0; i++) {
      const pid = i % S.players.length;
      const frontier = owned(pid).flatMap((id) => neighbors[id].filter((n) => free.has(n)));
      const id = frontier.length ? pick(frontier) : pick([...free]);
      S.terr[id] = { owner: pid, armies: 1 + Math.floor(rng() * rng() * 9) };
      free.delete(id);
    }
    const deck = ids.slice().sort(() => rng() - 0.5);
    S.players.forEach((p) => {
      S.hands[p.id] = p.kind === 'human' ? deck.splice(0, 3 + p.id) : [];
    });
    S.hands[0][0] = 'joker-1';
    const p = S.players;
    S.log = [
      [p[4], `${p[4].name} beendet den Zug.`],
      [p[4], `${p[4].name} erobert ${land(owned(4)[0])}.`],
      [p[3], `${p[3].name} zieht eine Karte.`],
      [p[0], `Zug 7: ${p[0].name} ist am Zug.`],
      [p[0], `${p[0].name} erhält 5 Verstärkung.`],
    ];
  }

  /* ---------- Karte ---------- */
  const badgePos = (id) => [pos[id][0] + 20, pos[id][1] + 20];

  function buildMap() {
    const g = map.geometry;
    const t = g.derivedMapGroupTransform;
    const tf = `translate(${t.translate[0]} ${t.translate[1]}) scale(${t.scale})`;
    const svg = svgEl(
      'svg',
      {
        viewBox: CFG.viewBox,
        role: 'group',
        'aria-label': 'Weltkarte: Pfeiltasten wechseln zum Nachbarland, Enter wählt aus',
      },
      'map',
    );
    svg.innerHTML = `
      <defs>
        <pattern id="p-stripes" width="10" height="10" patternUnits="userSpaceOnUse" patternTransform="rotate(45)"><rect width="4" height="10" fill="rgba(255,255,255,.55)"/><rect x="4" width="2" height="10" fill="rgba(0,0,0,.55)"/></pattern>
        <pattern id="p-dots" width="10" height="10" patternUnits="userSpaceOnUse"><circle cx="5" cy="5" r="2.6" fill="rgba(255,255,255,.6)"/><circle cx="5" cy="5" r="1.4" fill="rgba(0,0,0,.6)"/></pattern>
        <pattern id="p-cross" width="12" height="12" patternUnits="userSpaceOnUse"><path d="M0 0L12 12M12 0L0 12" stroke="rgba(255,255,255,.6)" stroke-width="3"/><path d="M0 0L12 12M12 0L0 12" stroke="rgba(0,0,0,.6)" stroke-width="1.2"/></pattern>
        <pattern id="p-grid" width="11" height="11" patternUnits="userSpaceOnUse"><path d="M0 0H11M0 0V11" stroke="rgba(255,255,255,.6)" stroke-width="3"/><path d="M0 0H11M0 0V11" stroke="rgba(0,0,0,.6)" stroke-width="1.2"/></pattern>
        <pattern id="p-wave" width="14" height="8" patternUnits="userSpaceOnUse"><path d="M0 4Q3.5 0 7 4T14 4" fill="none" stroke="rgba(255,255,255,.6)" stroke-width="3"/><path d="M0 4Q3.5 0 7 4T14 4" fill="none" stroke="rgba(0,0,0,.6)" stroke-width="1.2"/></pattern>
        <marker id="arrowhead" viewBox="0 0 10 10" refX="7" refY="5" markerWidth="5" markerHeight="5" orient="auto-start-reverse"><path class="arrowhead" d="M0 0L10 5L0 10z"/></marker>
        ${CFG.defs}
      </defs>
      <rect class="sea" x="-1000" y="-1000" width="3920" height="3080"/>
      <g class="sea-decor" aria-hidden="true">${CFG.seaDecor}</g>
      <g class="routes" aria-hidden="true"></g>
      <g class="continent-labels" aria-hidden="true"></g>
      <g class="lands" transform="${tf}"></g>
      <g class="marks" transform="${tf}" aria-hidden="true"></g>
      <g class="fx" aria-hidden="true"></g>
      <g class="badges" aria-hidden="true"></g>`;
    const o = g.legacyRenderTransform.seaRouteOffset;
    for (const r of g.seaRoutes) {
      $('.routes', svg).append(
        svgEl('line', { x1: r.points[0][0] + o, y1: r.points[0][1] + o, x2: r.points[1][0] + o, y2: r.points[1][1] + o }, 'sea-route'),
      );
    }
    if (CFG.continentLabels) {
      for (const c of map.logic.continents) {
        const ids = map.logic.territories.filter((x) => x.continent === c.id).map((x) => x.id);
        const manual = CFG.continentLabels[c.id];
        const cx = manual ? manual[0] : ids.reduce((s, id) => s + badgePos(id)[0], 0) / ids.length;
        const cy = manual ? manual[1] : Math.min(...ids.map((id) => badgePos(id)[1])) - 46;
        const label = svgEl('text', { x: cx, y: cy }, 'continent-label');
        label.textContent = `${names.continents[c.id]} +${c.bonus}`;
        $('.continent-labels', svg).append(label);
      }
    }
    for (const tr of map.logic.territories) {
      const d = g.territories[tr.id].svgPath;
      const group = svgEl('g', { role: 'button', tabindex: -1, 'data-id': tr.id, 'data-continent': tr.continent }, 'territory');
      group.append(svgEl('path', { d }, 'land'), svgEl('path', { d }, 'pattern'));
      $('.lands', svg).append(group);
      const [x, y] = badgePos(tr.id);
      const badge = svgEl('g', { transform: `translate(${x} ${y})`, 'data-id': tr.id }, 'badge');
      /* Innere Gruppe: Animationen (transform) überschreiben so nicht die Position */
      badge.innerHTML = `<g class="badge-body"><circle class="badge-shadow" r="20"/><circle class="badge-bg" r="20"/><text class="symbol" y="-3"></text><text class="count" y="15"></text></g>`;
      $('.badges', svg).append(badge);
    }
    svg.addEventListener('click', (e) => {
      const el = e.target.closest('.territory');
      if (el) activate(el.dataset.id);
    });
    svg.addEventListener('mouseover', (e) => {
      const el = e.target.closest('.territory');
      if (el) renderInfo(el.dataset.id);
    });
    svg.addEventListener('focusin', (e) => {
      const el = e.target.closest('.territory');
      if (el) {
        S.focus = el.dataset.id;
        renderMap();
        renderInfo(S.focus);
      }
    });
    svg.addEventListener('focusout', () => {
      S.focus = null;
      renderMap();
    });
    svg.addEventListener('keydown', onMapKey);
    slot('map').append(svg);
  }

  function onMapKey(e) {
    const el = e.target.closest('.territory');
    if (!el) return;
    const id = el.dataset.id;
    if (e.key === 'Enter' || e.key === ' ') {
      e.preventDefault();
      activate(id);
    } else if (e.key === 'Escape') {
      clearSelection();
    } else if (e.key.startsWith('Arrow')) {
      e.preventDefault();
      const dir = { ArrowLeft: [-1, 0], ArrowRight: [1, 0], ArrowUp: [0, -1], ArrowDown: [0, 1] }[e.key];
      let best = null;
      let bestScore = 0.2;
      for (const n of neighbors[id]) {
        const dx = pos[n][0] - pos[id][0];
        const dy = pos[n][1] - pos[id][1];
        const score = (dx * dir[0] + dy * dir[1]) / Math.hypot(dx, dy);
        if (score > bestScore) [best, bestScore] = [n, score];
      }
      if (best) {
        S.tabStop = best;
        renderMap();
        $(`.territory[data-id="${best}"]`).focus();
      }
    }
  }

  function sources() {
    if (S.aiToMove || S.winner !== null || me().kind !== 'human') return [];
    const mine = owned(S.current);
    if (S.phase === 'reinforce') return S.quota > 0 ? mine : [];
    if (S.phase === 'attack')
      return mine.filter((id) => S.terr[id].armies >= 2 && neighbors[id].some((n) => S.terr[n].owner !== S.current));
    if (S.phase === 'fortify')
      return mine.filter((id) => S.terr[id].armies >= 2 && neighbors[id].some((n) => S.terr[n].owner === S.current));
    return [];
  }

  function targets() {
    if (!S.source) return [];
    if (S.phase === 'attack') return neighbors[S.source].filter((n) => S.terr[n].owner !== S.current);
    if (S.phase === 'fortify') {
      const seen = new Set([S.source]);
      const queue = [S.source];
      while (queue.length) {
        for (const n of neighbors[queue.shift()]) {
          if (!seen.has(n) && S.terr[n].owner === S.current) {
            seen.add(n);
            queue.push(n);
          }
        }
      }
      seen.delete(S.source);
      return [...seen];
    }
    return [];
  }

  function renderMap() {
    const svg = $('svg.map');
    const src = sources();
    const tgt = targets();
    svg.classList.toggle('has-hints', src.length > 0 || tgt.length > 0);
    svg.dataset.phase = S.phase;
    if (!S.tabStop) S.tabStop = owned(S.current)[0];
    for (const el of $$('.territory', svg)) {
      const id = el.dataset.id;
      const t = S.terr[id];
      const p = S.players[t.owner];
      el.style.setProperty('--c', color(p));
      el.dataset.owner = t.owner;
      el.setAttribute('tabindex', id === S.tabStop ? 0 : -1);
      el.setAttribute('aria-pressed', id === S.source);
      el.setAttribute('aria-label', `${land(id)}, ${p.name}, ${t.armies} ${t.armies === 1 ? 'Einheit' : 'Einheiten'}`);
      el.classList.toggle('can-act', src.includes(id) || tgt.includes(id));
      el.classList.toggle('is-source', id === S.source);
      el.classList.toggle('is-target', tgt.includes(id));
      const pattern = PATTERNS[t.owner % PATTERNS.length];
      $('.pattern', el).setAttribute('fill', pattern ? `url(#p-${pattern})` : 'none');
      const badge = $(`.badge[data-id="${id}"]`, svg);
      badge.style.setProperty('--c', color(p));
      badge.style.setProperty('--on-c', onColor(color(p)));
      badge.classList.toggle('is-source', id === S.source);
      badge.classList.toggle('is-target', tgt.includes(id));
      badge.classList.toggle('is-focus', id === S.focus);
      badge.classList.toggle('dim', (src.length > 0 || tgt.length > 0) && !src.includes(id) && !tgt.includes(id));
      $('.symbol', badge).textContent = SYMBOLS[t.owner % SYMBOLS.length];
      const count = $('.count', badge);
      if (count.textContent !== String(t.armies)) {
        if (count.textContent !== '') bump(id, t.armies - Number(count.textContent));
        count.textContent = t.armies;
      }
    }
    /* Markierungen wie in world-map.html: Fokus außen, Ziel, Auswahl; je Halo + Kontur */
    const marks = $('.marks', svg);
    marks.replaceChildren();
    const mark = (id, kind) => {
      const d = map.geometry.territories[id].svgPath;
      if (kind === 'focus') marks.append(svgEl('path', { d }, 'mark-outer focus'));
      marks.append(svgEl('path', { d }, `mark-halo ${kind}`), svgEl('path', { d }, `mark ${kind}`));
    };
    if (S.focus) mark(S.focus, 'focus');
    tgt.forEach((id) => mark(id, 'target'));
    if (S.target) mark(S.target, 'chosen-target');
    if (S.source) mark(S.source, 'selected');
    drawArrow();
  }

  function drawArrow() {
    const fx = $('svg.map .fx');
    $$('.attack-arrow, .move-arrow', fx).forEach((el) => el.remove());
    const from = S.battle ? S.battle.from : S.source;
    const to = S.battle ? S.battle.to : S.target;
    if (!from || !to) return;
    fx.prepend(arrowPath(from, to, S.phase === 'fortify' ? 'move-arrow' : 'attack-arrow'));
  }

  function arrowPath(from, to, cls) {
    const [x1, y1] = badgePos(from);
    const [x2, y2] = badgePos(to);
    const len = Math.hypot(x2 - x1, y2 - y1);
    const ux = (x2 - x1) / len;
    const uy = (y2 - y1) / len;
    const mx = (x1 + x2) / 2 - uy * len * 0.18;
    const my = (y1 + y2) / 2 + ux * len * 0.18;
    const d = `M${x1 + ux * 28} ${y1 + uy * 28}Q${mx} ${my} ${x2 - ux * 34} ${y2 - uy * 34}`;
    return svgEl('path', { d, 'marker-end': 'url(#arrowhead)', pathLength: 100 }, cls);
  }

  function bump(id, delta) {
    const svg = $('svg.map');
    const badge = $(`.badge[data-id="${id}"]`, svg);
    badge.classList.remove('bump');
    void badge.getBoundingClientRect();
    badge.classList.add('bump');
    if (delta === 0) return;
    const [x, y] = badgePos(id);
    const text = svgEl('text', { x, y: y - 30 }, `float ${delta > 0 ? 'plus' : 'minus'}`);
    text.textContent = delta > 0 ? `+${delta}` : `−${-delta}`;
    $('.fx', svg).append(text);
    setTimeout(() => text.remove(), 1200);
    if (delta < 0) flash(id, 'hit', 500);
  }

  function flash(id, cls, ms) {
    const el = $(`.territory[data-id="${id}"]`);
    el.classList.remove(cls);
    void el.getBoundingClientRect();
    el.classList.add(cls);
    setTimeout(() => el.classList.remove(cls), ms);
  }

  /* ---------- Interaktion ---------- */
  function activate(id) {
    if (S.aiToMove || S.winner !== null) return;
    const mine = S.terr[id].owner === S.current;
    if (S.phase === 'reinforce') {
      if (mine && S.quota > 0) {
        S.source = id;
        S.count = Math.min(S.count, S.quota) || 1;
      }
    } else if (S.phase === 'attack') {
      if (S.source && targets().includes(id)) {
        S.target = id;
        S.dice = Math.min(3, S.terr[S.source].armies - 1);
      } else if (sources().includes(id)) {
        S.source = id;
        S.target = null;
      }
    } else if (S.phase === 'fortify') {
      if (S.source && targets().includes(id)) {
        S.target = id;
        S.count = 1;
      } else if (sources().includes(id)) {
        S.source = id;
        S.target = null;
      }
    }
    render();
  }

  function clearSelection() {
    S.source = S.target = null;
    render();
  }

  function log(player, text) {
    S.log.push([player, text, true]);
    renderLog();
  }

  function setPhase(phase, announce = true) {
    S.phase = phase;
    S.source = S.target = null;
    S.count = 1;
    if (announce) banner(PHASE_TITLE[phase], me());
    render();
  }

  function banner(text, player) {
    const el = slot('banner');
    if (!el) return;
    el.style.setProperty('--c', color(player));
    el.innerHTML = `<span class="banner-player">${SYMBOLS[player.id]} ${player.name}</span><strong class="banner-text">${text}</strong>`;
    el.classList.remove('show');
    void el.offsetWidth;
    el.classList.add('show');
    clearTimeout(banner.timer);
    banner.timer = setTimeout(() => el.classList.remove('show'), calm() ? 1200 : 1700);
  }

  const actions = {
    step(delta, key, min, max) {
      S[key] = Math.max(min, Math.min(max, S[key] + delta));
      renderAction();
      if (S.battle) renderBattle();
    },
    place() {
      const n = Math.min(S.count, S.quota);
      S.terr[S.source].armies += n;
      S.quota -= n;
      log(me(), `${me().name} setzt ${n} auf ${land(S.source)}.`);
      S.count = 1;
      if (S.quota === 0) S.source = null;
      render();
    },
    phase(phase) {
      setPhase(phase);
    },
    cancel: clearSelection,
    openBattle() {
      S.battle = { from: S.source, to: S.target, rolled: null, conquered: false };
      render();
    },
    roll: () => roll(),
    retreat() {
      S.battle = null;
      S.target = null;
      render();
    },
    occupy() {
      const b = S.battle;
      S.terr[b.from].armies -= S.count;
      S.terr[b.to].armies += S.count;
      log(me(), `${me().name} zieht ${S.terr[b.to].armies} nach ${land(b.to)}.`);
      S.battle = null;
      S.phase = 'attack';
      S.source = S.target = null;
      render();
    },
    fortify() {
      S.terr[S.source].armies -= S.count;
      S.terr[S.target].armies += S.count;
      log(me(), `${me().name} zieht ${S.terr[S.target].armies} nach ${land(S.target)}.`);
      actions.endTurn();
    },
    endTurn() {
      log(me(), `${me().name} beendet den Zug.`);
      S.source = S.target = null;
      const next = S.players[(S.current + 1) % S.players.length];
      if (next.kind === 'human') {
        S.handover = next.id;
        render();
      } else {
        startTurn(next.id);
      }
    },
    confirmHandover() {
      const id = S.handover;
      S.handover = null;
      startTurn(id);
    },
    card(id) {
      S.chosen = S.chosen.includes(id) ? S.chosen.filter((c) => c !== id) : [...S.chosen, id].slice(-3);
      renderCards();
    },
    trade() {
      S.hands[S.current] = S.hands[S.current].filter((c) => !S.chosen.includes(c));
      S.chosen = [];
      S.quota += 8;
      log(me(), `${me().name} tauscht Karten gegen 8 Einheiten.`);
      render();
    },
    newGame() {
      location.hash = '';
      location.reload();
    },
    startGame() {
      S.screen = 'game';
      render();
      banner('Verstärken', me());
    },
    seatColor(i, c) {
      S.players[i].colorId = Number(c);
      render();
    },
    seatKind(i, kind) {
      S.players[i].kind = kind;
      renderSetup();
    },
  };

  function startTurn(pid) {
    S.current = pid;
    if (pid === 0) S.turn += 1;
    S.quota = Math.max(3, Math.floor(owned(pid).length / 3));
    S.phase = 'reinforce';
    S.tabStop = null;
    log(me(), `Zug ${S.turn}: ${me().name} ist am Zug.`);
    banner(me().kind === 'ai' ? 'Die KI ist am Zug' : 'Verstärken', me());
    if (me().kind === 'ai') aiTurn();
    else render();
  }

  async function aiTurn() {
    S.aiToMove = true;
    render();
    await wait(1100);
    const home = owned(S.current).sort((a, b) => S.terr[b].armies - S.terr[a].armies)[0];
    S.terr[home].armies += S.quota;
    log(me(), `${me().name} setzt ${S.quota} auf ${land(home)}.`);
    S.quota = 0;
    render();
    await wait(1100);
    S.phase = 'attack';
    const enemy = neighbors[home].find((n) => S.terr[n].owner !== S.current);
    if (enemy) {
      S.battle = { from: home, to: enemy, silent: true };
      render();
      await wait(900);
      S.terr[enemy].armies = Math.max(1, S.terr[enemy].armies - 1);
      S.terr[home].armies -= 1;
      log(me(), `${me().name} greift ${land(enemy)} von ${land(home)} an: 6-3 gegen 5-4. Verluste: Angreifer 1, Verteidiger 1.`);
      render();
      await wait(1000);
      S.battle = null;
    }
    S.aiToMove = false;
    actions.endTurn();
  }

  async function roll(forced) {
    const b = S.battle;
    const a = S.terr[b.from];
    const d = S.terr[b.to];
    const nA = Math.min(S.dice, a.armies - 1);
    const nD = Math.min(2, d.armies);
    const throwDice = (n) => Array.from({ length: n }, () => 1 + Math.floor(rng() * 6)).sort((x, y) => y - x);
    const att = forced ? forced[0] : throwDice(nA);
    const def = forced ? forced[1] : throwDice(nD);
    b.rolled = { att, def, rolling: true };
    renderBattle();
    const tray = $('.battle .tray');
    let done = false;
    const skip = () => (done = true);
    tray.addEventListener('click', skip, { once: true });
    const end = performance.now() + (calm() ? 0 : CFG.rollMs);
    while (!done && performance.now() < end) {
      $$('.die.rolling', tray).forEach((el) => (el.dataset.value = 1 + Math.floor(Math.random() * 6)));
      await new Promise((r) => setTimeout(r, 80));
    }
    b.rolled.rolling = false;
    let lossA = 0;
    let lossD = 0;
    b.rolled.pairs = att.map((v, i) => (i < def.length ? (v > def[i] ? 'win' : 'lose') : ''));
    b.rolled.pairs.forEach((r) => (r === 'win' ? lossD++ : r === 'lose' ? lossA++ : 0));
    b.rolled.lossA = lossA;
    b.rolled.lossD = lossD;
    renderBattle();
    await wait(450);
    a.armies -= lossA;
    d.armies -= lossD;
    log(
      me(),
      `${me().name} greift ${land(b.to)} von ${land(b.from)} an: ${att.join('-')} gegen ${def.join('-')}. Verluste: Angreifer ${lossA}, Verteidiger ${lossD}.`,
    );
    if (d.armies === 0) {
      d.owner = S.current;
      b.conquered = true;
      S.phase = 'occupy';
      S.count = nA;
      b.min = nA;
      log(me(), `${me().name} erobert ${land(b.to)}.`);
      flash(b.to, 'conquered', 1400);
    }
    render();
  }

  /* ---------- Bereiche ---------- */
  const stepper = (key, min, max, unit = '') => `
    <span class="stepper">
      <button type="button" data-act="step" data-args="-1,${key},${min},${max}" aria-label="Weniger" ${S[key] <= min ? 'disabled' : ''}>−</button>
      <output aria-live="polite">${S[key]}${unit}</output>
      <button type="button" data-act="step" data-args="1,${key},${min},${max}" aria-label="Mehr" ${S[key] >= max ? 'disabled' : ''}>+</button>
    </span>`;
  const token = (p) =>
    `<span class="p-token" style="--c:${color(p)};--on-c:${onColor(color(p))}" aria-hidden="true">${SYMBOLS[p.id]}</span>`;
  const b = (t) => `<strong>${t}</strong>`;

  function renderStatus() {
    const p = me();
    fill(
      'status',
      `<span class="turn">Zug ${S.turn}</span>
       <span class="current" style="--c:${color(p)}">${token(p)}<span class="p-name">${p.name}</span>${p.kind === 'ai' ? '<span class="p-kind">KI</span>' : ''}</span>
       <span class="phase-name">${PHASE_TITLE[S.phase]}</span>`,
    );
    const idx = PHASES.findIndex(([id]) => id === (S.phase === 'occupy' ? 'attack' : S.phase));
    fill(
      'phases',
      `<ol class="phases" aria-label="Phasen des Zuges">${PHASES.map(
        ([id, label], i) =>
          `<li class="phase ${i === idx ? 'current' : i < idx ? 'done' : ''}" ${i === idx ? 'aria-current="step"' : ''}><span class="phase-no">${i + 1}</span><span class="phase-label">${label}</span></li>`,
      ).join('')}</ol>`,
    );
  }

  function renderAction() {
    const el = slot('action');
    if (!el) return;
    const src = S.source && b(land(S.source));
    const tgt = S.target && b(land(S.target));
    let html = '';
    if (S.winner !== null) html = '<p class="hint">Die Partie ist beendet.</p>';
    else if (S.aiToMove) html = `<p class="hint ai-thinking">Die KI ist am Zug <span class="dots" aria-hidden="true"><i></i><i></i><i></i></span></p>`;
    else if (S.phase === 'reinforce') {
      html = `<p class="lead">Noch ${b(S.quota)} ${S.quota === 1 ? 'Einheit' : 'Einheiten'} setzen.</p>`;
      if (S.quota === 0)
        html = `<p class="lead">Alle Einheiten sind gesetzt.</p><div class="row"><button type="button" class="btn primary" data-act="phase" data-args="attack">Zum Angriff</button></div>`;
      else if (S.source)
        html += `<div class="row"><span>Auf ${src}</span>${stepper('count', 1, S.quota)}<button type="button" class="btn primary" data-act="place">Setzen</button></div>`;
      else html += '<p class="hint">Wähle ein eigenes Land auf der Karte.</p>';
    } else if (S.phase === 'attack' || S.phase === 'occupy') {
      if (S.source && S.target)
        html = `<p class="lead">${src} greift ${tgt} an.</p><div class="row"><button type="button" class="btn primary" data-act="openBattle">Kampf beginnen</button><button type="button" class="btn" data-act="cancel">Auswahl aufheben</button></div>`;
      else if (S.source) html = `<p class="lead">Von ${src} aus.</p><p class="hint">Wähle ein markiertes Nachbarland als Ziel.</p>`;
      else html = '<p class="hint">Wähle ein markiertes eigenes Land als Angriffsquelle oder beende die Angriffsphase.</p>';
      html += `<div class="row"><button type="button" class="btn" data-act="phase" data-args="fortify">Angriff beenden</button></div>`;
    } else if (S.phase === 'fortify') {
      if (S.source && S.target)
        html = `<p class="lead">Von ${src} nach ${tgt}</p><div class="row">${stepper('count', 1, S.terr[S.source].armies - 1)}<button type="button" class="btn primary" data-act="fortify">Bewegen und Zug beenden</button><button type="button" class="btn" data-act="cancel">Auswahl aufheben</button></div>`;
      else html = '<p class="hint">Optional: Wähle ein eigenes Land mit mindestens 2 Einheiten und ein verbundenes Ziel.</p>';
      html += `<div class="row"><button type="button" class="btn" data-act="endTurn">Zug beenden</button></div>`;
    }
    el.innerHTML = `<h2 class="visually-hidden">Aktionen</h2>${html}`;
  }

  function renderInventory() {
    const p = me();
    const hidden = p.kind === 'ai';
    const mine = owned(p.id);
    const hand = S.hands[p.id];
    const n = (sym) => hand.filter((c) => cardSymbol(c) === sym).length;
    fill(
      'inventory',
      `<h2 class="panel-title">${hidden ? 'Zuschauersicht' : 'Dein Bestand'}</h2>
       <dl class="inv">
         <div class="inv-quota"><dt>Zu setzen</dt><dd>${S.quota}</dd></div>
         <div><dt>${icon('land')} Länder</dt><dd>${mine.length}</dd></div>
         <div><dt>${icon('army')} Einheiten</dt><dd>${mine.reduce((s, id) => s + S.terr[id].armies, 0)}</dd></div>
       </dl>
       ${hidden ? '' : `<ul class="card-counts" aria-label="Karten je Symbol">${['infantry', 'cavalry', 'artillery', 'joker']
         .map((s) => `<li>${icon(s)}<span class="visually-hidden">${CARD[s]}</span> ${n(s)}</li>`)
         .join('')}</ul>`}
       <h3 class="panel-sub">Kontinente</h3>
       <ul class="continents">${map.logic.continents
         .map((c) => {
           const ids = map.logic.territories.filter((t) => t.continent === c.id).map((t) => t.id);
           const have = ids.filter((id) => S.terr[id].owner === p.id).length;
           return `<li class="${have === ids.length ? 'complete' : ''}"><span class="c-name">${names.continents[c.id]}</span><span class="c-count">${have}/${ids.length}</span><span class="c-bonus">+${c.bonus}</span><span class="c-bar" style="--share:${have / ids.length}"></span></li>`;
         })
         .join('')}</ul>`,
    );
  }

  function missionText(id) {
    const m = map.logic.missions.find((x) => x.id === id);
    if (m.type === 'continents') {
      const list = m.continents.map((c) => names.continents[c]).join(' und ');
      return m.plusAnyContinent ? `Erobere ${list} sowie einen weiteren Kontinent deiner Wahl.` : `Erobere ${list}.`;
    }
    if (m.type === 'territories')
      return m.minArmiesEach > 1 ? `Besitze ${m.count} Länder mit jeweils mindestens ${m.minArmiesEach} Einheiten.` : `Besitze ${m.count} Länder.`;
    return `Besiege alle Armeen der Farbe ${COLOR_NAMES[m.colorId]}.`;
  }

  function renderMission() {
    const p = me();
    fill(
      'mission',
      p.kind === 'ai'
        ? ''
        : `<details class="mission" open><summary>Deine geheime Mission</summary><p>${missionText(p.missionId)}</p></details>`,
    );
  }

  function renderCards() {
    const p = me();
    const hand = p.kind === 'ai' ? [] : S.hands[p.id];
    const canTrade = S.phase === 'reinforce' && S.chosen.length === 3;
    fill(
      'cards',
      hand.length === 0
        ? ''
        : `<h2 class="panel-title">Deine Karten <span class="count-pill">${hand.length}</span></h2>
           <ul class="hand">${hand
             .map((id, i) => {
               const sym = cardSymbol(id);
               return `<li style="--i:${i};--n:${hand.length}"><button type="button" class="card ${S.chosen.includes(id) ? 'chosen' : ''}" data-symbol="${sym}" data-act="card" data-args="${id}" aria-pressed="${S.chosen.includes(id)}">
                 <span class="card-icon">${icon(sym)}</span><span class="card-land">${sym === 'joker' ? 'Joker' : land(id)}</span><span class="card-type">${sym === 'joker' ? 'zählt als jedes Symbol' : CARD[sym]}</span></button></li>`;
             })
             .join('')}</ul>
           <div class="row trade"><button type="button" class="btn" data-act="trade" ${canTrade ? '' : 'disabled'}>Tauschen</button><span class="hint">Nächster Tausch: 8 Einheiten</span></div>`,
    );
  }

  function renderPlayers() {
    const total = Object.keys(S.terr).length;
    fill(
      'players',
      `<h2 class="visually-hidden">Spieler</h2><ol class="players">${S.players
        .map((p) => {
          const mine = owned(p.id);
          return `<li class="player ${p.id === S.current ? 'active' : ''}" style="--c:${color(p)};--share:${mine.length / total}" ${p.id === S.current ? 'aria-current="true"' : ''}>
            ${token(p)}<span class="p-name">${p.name}</span>${p.kind === 'ai' ? '<span class="p-kind">KI</span>' : ''}
            <span class="p-stats"><span class="p-stat">${icon('land')}<span class="visually-hidden">Länder</span>${mine.length}</span><span class="p-stat">${icon('army')}<span class="visually-hidden">Einheiten</span>${mine.reduce((s, id) => s + S.terr[id].armies, 0)}</span><span class="p-stat">${icon('card')}<span class="visually-hidden">Karten</span>${p.kind === 'ai' ? 2 : S.hands[p.id].length}</span></span>
            <span class="p-share" aria-hidden="true"></span></li>`;
        })
        .join('')}</ol>`,
    );
  }

  function renderLog() {
    const el = fill(
      'log',
      `<h2 class="panel-title" id="log-title">Protokoll</h2><ol class="log" aria-labelledby="log-title">${S.log
        .slice(-40)
        .map(([p, text, fresh]) => `<li class="${fresh ? 'new' : ''}" style="--c:${color(p)}">${text}</li>`)
        .join('')}</ol>`,
    );
    S.log.forEach((line) => (line[2] = false));
    if (el) $('.log', el).scrollTop = 1e6;
  }

  function renderInfo(id) {
    const el = slot('info');
    if (!el) return;
    if (!id) {
      el.innerHTML = '<span class="hint">Fahre über ein Land oder wähle es mit den Pfeiltasten.</span>';
      return;
    }
    const t = S.terr[id];
    const p = S.players[t.owner];
    const c = map.logic.territories.find((x) => x.id === id).continent;
    el.innerHTML = `<strong class="info-name">${land(id)}</strong><span class="info-continent">${names.continents[c]}</span><span class="info-owner">${token(p)}${p.name}</span><span class="info-armies">${t.armies} ${t.armies === 1 ? 'Einheit' : 'Einheiten'}</span>`;
  }

  const die = (v, cls) => `<span class="die ${cls}" data-value="${v}" role="img" aria-label="${v}">${'<i></i>'.repeat(9)}</span>`;

  function renderBattle() {
    const el = slot('battle');
    if (!el) return;
    const bt = S.battle;
    el.hidden = !bt || bt.silent;
    if (el.hidden) {
      el.innerHTML = '';
      return;
    }
    const a = S.terr[bt.from];
    const d = S.terr[bt.to];
    const pa = me();
    const pd = bt.conquered ? bt.defender : S.players[d.owner];
    bt.defender = pd;
    const maxDice = Math.min(3, a.armies - 1);
    S.dice = Math.max(1, Math.min(S.dice, maxDice));
    const r = bt.rolled;
    const side = (cls, p, id, armies, dice) => `
      <div class="side ${cls}" style="--c:${color(p)};--on-c:${onColor(color(p))}">
        <span class="side-role">${cls === 'attacker' ? 'Angriff' : 'Verteidigung'}</span>
        <strong class="side-land">${land(id)}</strong>
        <span class="side-owner">${token(p)}${p.name}</span>
        <span class="side-armies"><span class="num">${armies}</span> ${armies === 1 ? 'Einheit' : 'Einheiten'}</span>
        <span class="dice">${dice}</span>
      </div>`;
    const attDice = r
      ? r.att.map((v, i) => die(v, r.rolling ? 'rolling' : r.pairs[i])).join('')
      : Array.from({ length: S.dice }, () => die(6, 'idle')).join('');
    const defDice = r
      ? r.def.map((v, i) => die(v, r.rolling ? 'rolling' : r.pairs[i] === 'win' ? 'lose' : 'win')).join('')
      : Array.from({ length: Math.min(2, d.armies) }, () => die(6, 'idle')).join('');
    let controls;
    if (bt.conquered) {
      const max = a.armies - 1;
      S.count = Math.max(bt.min, Math.min(S.count, max));
      controls = `<p class="result conquered-text">${b(land(bt.to))} ist erobert.</p>
        <label class="occupy"><span>Nachrücken mit ${b(`<output>${S.count}</output>`)} von ${max}</span>
          <input type="range" min="${Math.min(bt.min, max)}" max="${max}" value="${S.count}" data-range="count"></label>
        <div class="row"><button type="button" class="btn primary" data-act="occupy">Nachrücken</button></div>`;
    } else if (r && r.rolling) {
      controls = '<p class="result">Die Würfel rollen … <span class="hint">Klick überspringt.</span></p>';
    } else if (a.armies < 2) {
      controls = `<p class="result">${land(bt.from)} hat nur noch 1 Einheit und kann nicht weiter angreifen.</p><div class="row"><button type="button" class="btn primary" data-act="retreat">Schließen</button></div>`;
    } else {
      controls = `${r ? `<p class="result">Verluste: Angriff ${b(r.lossA)}, Verteidigung ${b(r.lossD)}</p>` : ''}
        <div class="row"><span>Würfel</span>${stepper('dice', 1, maxDice)}
        <button type="button" class="btn primary" data-act="roll">${r ? 'Noch einmal würfeln' : 'Würfeln'}</button>
        <button type="button" class="btn" data-act="retreat">Rückzug</button></div>`;
    }
    el.innerHTML = `<div class="battle" role="dialog" aria-modal="true" aria-labelledby="battle-title">
        <h2 id="battle-title" class="battle-title">${land(bt.from)} gegen ${land(bt.to)}</h2>
        <div class="tray">${side('attacker', pa, bt.from, a.armies, attDice)}<span class="versus" aria-hidden="true">gegen</span>${side('defender', pd, bt.to, d.armies, defDice)}</div>
        <div class="balance" aria-hidden="true" style="--a:${a.armies};--d:${Math.max(d.armies, 0.001)};--ca:${color(pa)};--cd:${color(pd)}"><i></i><i></i></div>
        <div class="battle-controls" aria-live="polite">${controls}</div>
      </div>`;
  }

  function renderOverlays() {
    const ho = slot('handover');
    if (ho) {
      ho.hidden = S.handover == null;
      if (!ho.hidden) {
        const p = S.players[S.handover];
        ho.innerHTML = `<div class="handover" role="dialog" aria-modal="true" aria-labelledby="handover-title" style="--c:${color(p)};--on-c:${onColor(color(p))}">
          ${token(p)}<h2 id="handover-title">Übergabe an ${p.name}</h2>
          <p>Bitte das Gerät an ${p.name} weitergeben. Karten und Mission bleiben bis zur Bestätigung verdeckt.</p>
          <button type="button" class="btn primary" data-act="confirmHandover">Ich bin ${p.name}</button></div>`;
        $('button', ho).focus();
      }
    }
    const go = slot('gameover');
    if (go) {
      go.hidden = S.winner === null;
      if (!go.hidden) {
        const w = S.players[S.winner];
        go.innerHTML = `<div class="gameover" role="dialog" aria-modal="true" aria-labelledby="gameover-title" style="--c:${color(w)};--on-c:${onColor(color(w))}">
          ${token(w)}<h2 id="gameover-title">${w.name} gewinnt die Partie</h2>
          <h3>Missionen</h3>
          <ul class="missions">${S.players.map((p) => `<li style="--c:${color(p)}">${token(p)}<span><strong>${p.name}</strong> ${missionText(p.missionId)}</span></li>`).join('')}</ul>
          <button type="button" class="btn primary" data-act="newGame">Neue Partie</button></div>`;
      }
    }
  }

  function renderSetup() {
    const el = slot('setup');
    if (!el) return;
    const seg = (name, options, value) =>
      `<span class="seg" role="radiogroup">${options
        .map(([v, label]) => `<label><input type="radio" name="${name}" value="${v}" ${v === value ? 'checked' : ''}><span>${label}</span></label>`)
        .join('')}</span>`;
    el.innerHTML = `<main class="setup">
        <header class="setup-head"><h1 class="title"><span class="title-main">Risiko</span><span class="title-sub">die bib Version</span></h1></header>
        <form class="setup-form" onsubmit="return false">
          <h2>Neue Partie an diesem Gerät</h2>
          <ol class="seats">${S.players
            .map(
              (p, i) => `<li class="seat" style="--c:${color(p)};--on-c:${onColor(color(p))}">
              ${token(p)}
              <input type="text" value="${p.name}" maxlength="20" aria-label="Name von Spieler ${i + 1}">
              <span class="swatches" role="radiogroup" aria-label="Farbe von Spieler ${i + 1}">${[1, 2, 3, 4, 5, 6]
                .map((c) => {
                  const taken = S.players.some((o) => o !== p && o.colorId === c);
                  return `<button type="button" class="swatch" role="radio" aria-checked="${c === p.colorId}" aria-label="${COLOR_NAMES[c]}" style="--c:${CFG.colors[c]}" data-act="seatColor" data-args="${i},${c}" ${taken ? 'disabled' : ''}></button>`;
                })
                .join('')}</span>
              <span class="seg kind" role="radiogroup" aria-label="Art von Spieler ${i + 1}">
                <button type="button" role="radio" aria-checked="${p.kind === 'human'}" data-act="seatKind" data-args="${i},human">Mensch</button>
                <button type="button" role="radio" aria-checked="${p.kind === 'ai'}" data-act="seatKind" data-args="${i},ai">KI</button></span>
              <button type="button" class="btn remove" aria-label="Spieler ${i + 1} entfernen">Entfernen</button></li>`,
            )
            .join('')}</ol>
          <button type="button" class="btn add">Spieler hinzufügen</button>
          <fieldset class="rules"><legend>Regeln</legend>
            <div class="rule"><span class="rule-name">Siegbedingung</span>${seg('victory', [['w', 'Weltherrschaft'], ['m', 'Geheime Missionen']], 'm')}</div>
            <div class="rule"><span class="rule-name">Kartenwerte</span>${seg('cards', [['e', 'Steigend'], ['f', 'Fest']], 'e')}</div>
            <div class="rule"><span class="rule-name">Joker</span>${seg('jokers', [['n', 'Ohne'], ['c', 'Mit 2 Jokern']], 'c')}</div>
          </fieldset>
          <div class="row setup-actions"><button type="button" class="btn primary big" data-act="startGame">Partie starten</button><button type="button" class="btn">Letzte Partie fortsetzen</button></div>
        </form></main>`;
  }

  function render() {
    document.body.dataset.screen = S.screen;
    document.body.dataset.phase = S.phase;
    document.body.style.setProperty('--current', color(me()));
    document.body.style.setProperty('--on-current', onColor(color(me())));
    const setup = slot('setup');
    if (setup) setup.hidden = S.screen !== 'setup';
    $$('[data-screen-part="game"]').forEach((el) => (el.hidden = S.screen !== 'game'));
    if (S.screen === 'setup') return renderSetup();
    renderMap();
    renderStatus();
    renderAction();
    renderInventory();
    renderMission();
    renderCards();
    renderPlayers();
    renderLog();
    renderBattle();
    renderOverlays();
    renderInfo(S.focus);
  }

  /* ---------- Mockup-Steuerung (nicht Teil des Entwurfs) ---------- */
  const demos = {
    setup() {
      S.screen = 'setup';
    },
    reinforce() {
      S.source = owned(0).sort((a, b) => S.terr[b].armies - S.terr[a].armies)[1];
      S.count = 3;
    },
    attack() {
      S.phase = 'attack';
      S.source = sources().sort((a, b) => S.terr[b].armies - S.terr[a].armies)[0];
    },
    battle() {
      demos.attack();
      S.target = targets().sort((a, b) => S.terr[a].armies - S.terr[b].armies)[0];
      S.terr[S.source].armies = Math.max(S.terr[S.source].armies, 6);
      S.battle = { from: S.source, to: S.target, rolled: null, conquered: false };
    },
    occupy() {
      demos.battle();
      S.terr[S.target].armies = 1;
      setTimeout(() => roll([[6, 5, 3], [2]]), 300);
    },
    fortify() {
      S.phase = 'fortify';
      S.quota = 0;
      S.source = sources().sort((a, b) => S.terr[b].armies - S.terr[a].armies)[0];
      S.target = targets()[0];
      S.count = 2;
    },
    handover() {
      S.handover = 1;
    },
    ai() {
      S.current = 2;
      setTimeout(() => startTurn(3), 50);
    },
    gameover() {
      S.winner = 0;
      S.phase = 'gameOver';
    },
  };

  function buildControl() {
    const items = [
      ['setup', 'Setup'], ['', 'Partie'], ['reinforce', 'Verstärken'], ['attack', 'Angreifen'], ['battle', 'Kampf'],
      ['occupy', 'Nachrücken'], ['fortify', 'Bewegen'], ['handover', 'Übergabe'], ['ai', 'KI-Zug'], ['gameover', 'Sieg'],
    ];
    const el = document.createElement('aside');
    el.className = 'mock-ctl';
    el.innerHTML = `<details><summary>Mockup-Steuerung</summary>
      <p>Nicht Teil des Entwurfs. Springt direkt in einen Zustand.</p>
      <nav>${items.map(([id, label]) => `<a href="#${id}">${label}</a>`).join('')}</nav>
      <label><input type="checkbox" id="calm"> Bewegung reduzieren</label>
      <a class="back" href="index.html">Zur Übersicht</a></details>`;
    document.body.append(el);
    $('#calm').addEventListener('change', (e) => document.documentElement.classList.toggle('calm', e.target.checked));
    addEventListener('hashchange', () => location.reload());
  }

  /* ---------- Start ---------- */
  document.addEventListener('click', (e) => {
    const el = e.target.closest('[data-act]');
    if (!el || el.disabled) return;
    const args = el.dataset.args ? el.dataset.args.split(',').map((v) => (v !== '' && !isNaN(v) ? Number(v) : v)) : [];
    actions[el.dataset.act](...args);
  });
  document.addEventListener('input', (e) => {
    if (e.target.dataset.range) {
      S[e.target.dataset.range] = Number(e.target.value);
      const out = e.target.closest('label').querySelector('output');
      if (out) out.textContent = e.target.value;
    }
  });
  document.addEventListener('keydown', (e) => {
    if (e.key === 'Escape' && S.battle && !S.battle.conquered && !S.battle.silent && !S.battle.rolled?.rolling)
      actions.retreat();
  });

  fetch(CFG.mapUrl)
    .then((r) => r.json())
    .then((json) => {
      map = json;
      names = map.i18n.de;
      pos = Object.fromEntries(Object.entries(map.geometry.territories).map(([id, g]) => [id, g.labelPosition]));
      neighbors = Object.fromEntries(map.logic.territories.map((t) => [t.id, []]));
      for (const [a, c] of map.logic.edges) {
        neighbors[a].push(c);
        neighbors[c].push(a);
      }
      initState();
      buildMap();
      buildControl();
      const demo = location.hash.slice(1);
      if (demos[demo]) demos[demo]();
      render();
      document.body.classList.add('ready');
    })
    .catch((err) => {
      document.body.insertAdjacentHTML(
        'afterbegin',
        `<p class="load-error" role="alert">Kartendaten nicht geladen (${err.message}). Die Mockups brauchen einen lokalen Webserver ab Repo-Wurzel, siehe docs/design/UI_ALTERNATIVEN.md §1.</p>`,
      );
    });
})();
