// agent-pointer: lets an agent show the user where to click, in a browser the agent drives
// (Claude Code's browser pane, Playwright). Run this whole file in the page once, then call
// agentPointer.point(target, options). See instructions.md in this folder.
(() => {
  'use strict';

  const VERSION = 3;
  // A page element with id="agentPointer" also shows up as window.agentPointer: only trust a
  // value that has our point function.
  const existing = typeof window.agentPointer?.point === 'function' ? window.agentPointer : null;
  if (existing && existing.version >= VERSION) {
    return `agent-pointer ${existing.version} already loaded`;
  }
  if (existing) {
    existing.clear();
  }

  const ROLES = {
    button: 'button,[role=button],input[type=button],input[type=submit],input[type=reset],summary',
    link: 'a[href],[role=link]',
    textbox: 'input:not([type]),input[type=text],input[type=search],input[type=email],input[type=url],'
      + 'input[type=password],input[type=tel],input[type=number],textarea,[contenteditable=""],'
      + '[contenteditable=true],[role=textbox],[role=searchbox]',
    checkbox: 'input[type=checkbox],[role=checkbox],[role=switch]',
    radio: 'input[type=radio],[role=radio]',
    combobox: 'select,[role=combobox]',
    tab: '[role=tab]',
    menuitem: '[role=menuitem],[role=menuitemcheckbox],[role=menuitemradio]',
    option: 'option,[role=option]',
    heading: 'h1,h2,h3,h4,h5,h6,[role=heading]',
    img: 'img,svg[role=img],[role=img]',
  };
  const INTERACTIVE = 'button,a[href],input,select,textarea,summary,label,[role=button],[role=link],'
    + '[role=tab],[role=menuitem],[role=option],[role=checkbox],[role=switch],[role=radio],'
    + '[role=combobox],[role=textbox],[tabindex]:not([tabindex="-1"])';
  const SKIP = new Set(['SCRIPT', 'STYLE', 'NOSCRIPT', 'TEMPLATE', 'HEAD', 'META', 'LINK']);
  const FINGER_TIP = { x: 11.25, y: 1.7 };
  const CURSOR_TIP = { x: 1.6, y: 1.6 };
  const HAS_POPOVER = typeof HTMLElement.prototype.showPopover === 'function';
  // How often a missing target is looked up again: a text search walks the whole page.
  const LOOKUP_MS = 250;
  // Every property is !important so no rule on the page can hide, move or fade the host.
  const HOST_CSS = [
    'all:initial', 'display:block', 'position:fixed', 'inset:0', 'width:auto', 'height:auto', 'margin:0',
    'padding:0', 'border:0', 'background:transparent', 'overflow:visible', 'pointer-events:none',
    'z-index:2147483647', 'opacity:1', 'visibility:visible', 'transform:none', 'filter:none',
    'transition:none', 'animation:none', 'color-scheme:normal',
  ].map((p) => `${p} !important`).join(';');

  let active = null;
  let nextId = 1;
  /** How the last pointer went away: { id, reason, matched }. Reset by every point call. */
  let ended = null;

  const norm = (s) => (s || '').replace(/\s+/g, ' ').trim().toLowerCase();

  /** 3 for an exact match, 2 for a prefix, 1 for a substring, 0 for none. */
  function score(value, query) {
    const v = norm(value);
    if (!v || !query) {
      return 0;
    }
    if (v === query) {
      return 3;
    }
    if (v.startsWith(query)) {
      return 2;
    }
    return v.includes(query) ? 1 : 0;
  }

  function isVisible(el) {
    if (!el || !el.isConnected || el.closest('[data-agent-pointer]')) {
      return false;
    }
    if (el.checkVisibility && !el.checkVisibility({ checkOpacity: true, checkVisibilityCSS: true })) {
      return false;
    }
    const r = el.getBoundingClientRect();
    return r.width > 0 && r.height > 0;
  }

  /** The names a person or a screen reader would know the element by. */
  function names(el) {
    const out = [];
    const push = (v) => { if (v && norm(v)) { out.push(v); } };
    push(el.getAttribute('aria-label'));
    const labelledBy = el.getAttribute('aria-labelledby');
    if (labelledBy) {
      push(labelledBy.split(/\s+/).map((id) => document.getElementById(id)?.textContent || '').join(' '));
    }
    if (el.labels) {
      for (const label of el.labels) {
        push(label.textContent);
      }
    }
    if (!['INPUT', 'TEXTAREA', 'SELECT'].includes(el.tagName)) {
      push(el.innerText);
    } else if (['button', 'submit', 'reset'].includes(el.type)) {
      push(el.value);
    }
    push(el.getAttribute('title'));
    push(el.getAttribute('placeholder'));
    push(el.getAttribute('alt'));
    return out;
  }

  const bestScore = (el, query) => Math.max(0, ...names(el).map((n) => score(n, query)));

  function byRole(role, name) {
    const selector = ROLES[role] || `[role="${CSS.escape(role)}"]`;
    const query = norm(name);
    return [...document.querySelectorAll(selector)]
      .filter((el) => {
        const explicit = el.getAttribute('role');
        return !explicit || selector.includes(`[role=${explicit}]`) || explicit === role;
      })
      .filter(isVisible)
      .map((el) => ({ el, score: query ? bestScore(el, query) : 1 }))
      .filter((c) => c.score > 0);
  }

  /** The nearest clickable ancestor within three levels, else the element itself. */
  function promote(el) {
    let node = el;
    for (let i = 0; i < 4 && node && node !== document.body; i++) {
      if (node.matches(INTERACTIVE)) {
        return node;
      }
      node = node.parentElement;
    }
    return el;
  }

  function byText(text) {
    const query = norm(text);
    const hits = [];
    for (const el of document.body.querySelectorAll('*')) {
      if (SKIP.has(el.tagName)) {
        continue;
      }
      const s = Math.max(score(el.textContent, query),
        score(el.getAttribute('aria-label'), query),
        score(el.getAttribute('title'), query),
        score(el.getAttribute('placeholder'), query));
      if (s > 0 && isVisible(el)) {
        hits.push({ el, score: s });
      }
    }
    // Keep the deepest match: drop any element that holds another match scoring at least as well.
    // Each hit marks its ancestors with its score, so this is hits x depth rather than hits squared.
    const bestBelow = new Map();
    for (const h of hits) {
      for (let p = h.el.parentElement; p; p = p.parentElement) {
        if ((bestBelow.get(p) || 0) >= h.score) {
          break;
        }
        bestBelow.set(p, h.score);
      }
    }
    const deepest = hits.filter((h) => (bestBelow.get(h.el) || 0) < h.score);
    const seen = new Set();
    const out = [];
    for (const h of deepest) {
      const el = promote(h.el);
      if (!seen.has(el)) {
        seen.add(el);
        out.push({ el, score: Math.max(h.score, bestScore(el, query)) });
      }
    }
    return out;
  }

  function describe(el) {
    const role = el.getAttribute('role') || el.tagName.toLowerCase();
    const name = norm(names(el)[0] || '').slice(0, 60);
    const id = el.id ? `#${el.id}` : '';
    return name ? `${role}${id} "${name}"` : `${role}${id}`;
  }

  /** Visible clickable things whose name shares a word with the query, for a not-found reply. */
  function suggestions(query) {
    const words = norm(query).split(' ').filter((w) => w.length > 2);
    return [...document.querySelectorAll(INTERACTIVE)]
      .filter(isVisible)
      .filter((el) => words.length === 0 || names(el).some((n) => words.some((w) => norm(n).includes(w))))
      .slice(0, 8)
      .map(describe);
  }

  /** Candidates as [{ el, score }], best first, or { error }. */
  function find(spec) {
    if (spec.element instanceof Element) {
      return { list: isVisible(spec.element) ? [{ el: spec.element, score: 3 }] : [] };
    }
    let list;
    if (spec.selector) {
      try {
        list = [...document.querySelectorAll(spec.selector)].filter(isVisible).map((el) => ({ el, score: 3 }));
      } catch (e) {
        return { error: { ok: false, reason: 'bad-selector', message: String(e.message || e) } };
      }
    } else if (spec.role) {
      list = byRole(spec.role, spec.name);
    } else if (spec.text) {
      list = byText(spec.text);
    } else {
      return { error: { ok: false, reason: 'bad-target', message: 'Give selector, role (+ name), text, element or x and y.' } };
    }
    // Stable sort: best score first, then clickable things, then document order.
    list.sort((a, b) => (b.score - a.score) || (Number(b.el.matches(INTERACTIVE)) - Number(a.el.matches(INTERACTIVE))));
    return { list };
  }

  function normalizeTarget(target) {
    if (target instanceof Element) {
      return { element: target };
    }
    if (typeof target === 'string') {
      return { selector: target };
    }
    return target || {};
  }

  const SVG_FINGER = '<svg viewBox="0 0 32 40" width="36" height="45" aria-hidden="true"><g fill="currentColor" stroke="#1b1b1f" '
    + 'stroke-width="1.6" stroke-linejoin="round" stroke-linecap="round"><path d="M6.8 20V4.7A3.2 3.2 0 0 1 13.2 4.7V16.5'
    + 'A2.5 2.5 0 0 1 18.2 16.5V17.5A2.5 2.5 0 0 1 23.2 17.5V18.5A2.5 2.5 0 0 1 28.2 18.5V29C28.2 34 24.5 38 19.5 38H15'
    + 'C12 38 9.5 36.6 7.8 34.4L1.2 25.6C.2 24.2 .4 22.3 1.8 21.4C3 20.6 4.6 20.8 5.6 21.9L6.8 23.2Z"/>'
    + '<path d="M13.2 16.5V22M18.2 17.5V22.5M23.2 18.5V23" fill="none"/></g></svg>';
  const SVG_CURSOR = '<svg viewBox="0 0 20 28" width="24" height="34" aria-hidden="true"><path d="M1.3 1.3V23l5.4-5.3'
    + 'L10.6 26.5l3.6-1.5-3.9-8.8h7.5Z" fill="currentColor" stroke="#1b1b1f" stroke-width="1.5" stroke-linejoin="round"/></svg>';

  function css(color) {
    return `
      :host { all: initial; }
      .layer { position: fixed; inset: 0; pointer-events: none; }
      .box { position: fixed; left: 0; top: 0; border: 2px solid ${color}; border-radius: 6px;
        box-shadow: 0 0 0 4px color-mix(in srgb, ${color} 25%, transparent); }
      .ring { position: fixed; left: 0; top: 0; width: 28px; height: 28px; margin: -14px 0 0 -14px;
        border-radius: 50%; border: 3px solid ${color}; animation: pulse 1.2s ease-out infinite; }
      .hand { position: fixed; left: 0; top: 0; color: ${color}; filter: drop-shadow(0 2px 3px rgb(0 0 0 / 35%));
        transform-origin: 0 0; }
      .label { position: fixed; left: 0; top: 0; max-width: 280px; padding: 6px 10px; border-radius: 6px;
        background: #1b1b1f; color: #fff; font: 500 13px/1.35 system-ui, sans-serif;
        box-shadow: 0 2px 8px rgb(0 0 0 / 30%); white-space: pre-wrap; }
      [hidden] { display: none !important; }
      @keyframes pulse { from { transform: scale(.5); opacity: 1; } to { transform: scale(1.9); opacity: 0; } }
      @media (prefers-reduced-motion: reduce) { .ring { animation: none; opacity: .8; } }`;
  }

  function buildHost(opts) {
    const host = document.createElement('div');
    host.setAttribute('data-agent-pointer', '');
    host.style.cssText = HOST_CSS;
    if (HAS_POPOVER) {
      host.setAttribute('popover', 'manual');
    }
    const root = host.attachShadow({ mode: 'open' });
    root.innerHTML = `<style>${css(opts.color)}</style><div class="layer"><div class="box" hidden></div>`
      + `<div class="ring"></div><div class="hand">${opts.style === 'cursor' ? SVG_CURSOR : SVG_FINGER}</div>`
      + '<div class="label" hidden></div></div>';
    const label = root.querySelector('.label');
    if (opts.label) {
      label.textContent = opts.label;
      label.hidden = false;
    }
    if (opts.style === 'cursor') {
      root.querySelector('.ring').hidden = true;
    }
    return {
      host,
      box: root.querySelector('.box'),
      ring: root.querySelector('.ring'),
      hand: root.querySelector('.hand'),
      label,
    };
  }

  /** Puts the pointer (and its own top-layer entry) back above anything opened after it. */
  function raise(a) {
    const host = a.parts.host;
    if (!host.isConnected) {
      document.body.appendChild(host);
    }
    if (!HAS_POPOVER) {
      return;
    }
    if (!host.hasAttribute('popover')) {
      host.setAttribute('popover', 'manual');
    }
    if (host.matches(':popover-open')) {
      host.hidePopover();
    }
    host.showPopover();
  }

  /** Dialogs and popovers in the top layer now, other than ours. */
  function topLayer(a) {
    try {
      return new Set([...document.querySelectorAll('dialog[open],[popover]:popover-open')]
        .filter((e) => e !== a.parts.host));
    } catch {
      return new Set();
    }
  }

  /** True when something entered the top layer since the last frame, or ours left it. */
  function needsRaise(a) {
    const now = topLayer(a);
    const opened = [...now].some((e) => !a.topLayer.has(e));
    a.topLayer = now;
    const host = a.parts.host;
    return opened || !host.isConnected || (HAS_POPOVER && !host.matches(':popover-open'));
  }

  function hideParts(a) {
    a.parts.hand.hidden = a.parts.ring.hidden = a.parts.box.hidden = a.parts.label.hidden = true;
  }

  /** Keeps a.el pointing at a visible target. Returns false while there is none to show. */
  function refreshTarget(a, now) {
    if (isVisible(a.el)) {
      return true;
    }
    // Keep the last element (it may only be fading in) and look the target up again now and
    // then: renderers such as Blazor replace nodes. An element target cannot be looked up again.
    if (!a.spec.element && now - a.lastLookup >= LOOKUP_MS) {
      a.lastLookup = now;
      const found = find(a.spec);
      // Only a match as good as the first one: while the target is gone, a container whose
      // text merely includes it would otherwise win and the pointer would stay on it.
      const again = found.list && found.list.filter((c) => c.score >= a.score)[a.spec.index || 0];
      if (again) {
        a.el = again.el;
      }
    }
    return isVisible(a.el);
  }

  function place(a, now) {
    let rect = null;
    let px;
    let py;
    if (a.point) {
      px = a.point.x;
      py = a.point.y;
    } else {
      if (!refreshTarget(a, now)) {
        hideParts(a);
        return;
      }
      rect = a.el.getBoundingClientRect();
      px = rect.left + rect.width / 2;
      py = rect.top + rect.height / 2;
    }
    const { box, ring, hand, label } = a.parts;
    hand.hidden = false;
    ring.hidden = a.opts.style === 'cursor';
    label.hidden = !a.opts.label;
    if (rect && a.opts.highlight) {
      box.hidden = false;
      box.style.transform = `translate(${rect.left - 4}px, ${rect.top - 4}px)`;
      box.style.width = `${rect.width + 8}px`;
      box.style.height = `${rect.height + 8}px`;
    } else {
      box.hidden = true;
    }
    ring.style.left = `${px}px`;
    ring.style.top = `${py}px`;
    const tip = a.opts.style === 'cursor' ? CURSOR_TIP : FINGER_TIP;
    const handH = a.opts.style === 'cursor' ? 34 : 45;
    // Near the bottom edge the finger points down from above instead.
    const flip = a.opts.style !== 'cursor' && py + handH + 40 > window.innerHeight;
    hand.style.transform = flip
      ? `translate(${px}px, ${py}px) rotate(180deg) translate(${-tip.x}px, ${-tip.y}px)`
      : `translate(${px - tip.x}px, ${py - tip.y}px)`;
    if (!label.hidden) {
      const lw = label.offsetWidth;
      const lh = label.offsetHeight;
      let lx = px + 26;
      let ly = flip ? py - handH - lh - 4 : py + handH - 6;
      if (lx + lw > window.innerWidth - 8) {
        lx = Math.max(8, px - lw - 26);
      }
      ly = Math.min(Math.max(8, ly), window.innerHeight - lh - 8);
      label.style.transform = `translate(${lx}px, ${ly}px)`;
    }
    a.last = { x: Math.round(px), y: Math.round(py) };
  }

  function tick(now) {
    const a = active;
    if (!a) {
      return;
    }
    // Schedule the next frame first: one failing frame must not stop the tracking.
    a.raf = requestAnimationFrame(tick);
    try {
      if (needsRaise(a)) {
        raise(a);
      }
    } catch (e) {
      a.error = String(e.message || e);
    }
    try {
      place(a, now);
    } catch (e) {
      a.error = String(e.message || e);
    }
  }

  function end(reason) {
    const a = active;
    if (!a) {
      return false;
    }
    active = null;
    ended = { id: a.id, reason, matched: a.el ? describe(a.el) : 'point' };
    cancelAnimationFrame(a.raf);
    clearTimeout(a.timer);
    window.removeEventListener('pointerdown', a.onHit, true);
    window.removeEventListener('click', a.onHit, true);
    window.removeEventListener('keydown', a.onKey, true);
    a.parts.host.remove();
    return true;
  }

  const clear = () => end('cleared');

  /** True when the event landed on the target: the element, or within 24px of a point target. */
  function isHit(a, e) {
    if (a.el) {
      return e.target instanceof Node && a.el.contains(e.target);
    }
    return a.last !== null && Math.hypot(e.clientX - a.last.x, e.clientY - a.last.y) < 24;
  }

  function withDefaults(options) {
    const given = Object.fromEntries(Object.entries(options || {}).filter(([, v]) => v !== undefined));
    return {
      label: '', style: 'finger', ttl: 10000, color: '#72c485', highlight: true, scroll: true,
      dismissOnClick: true, ...given,
    };
  }

  /** Finds the target. Returns { el, matches } or a failed reply for the agent. */
  function resolve(spec) {
    const found = find(spec);
    if (found.error) {
      return { reply: found.error };
    }
    const list = found.list;
    const index = spec.index || 0;
    const pick = list[index];
    if (!pick) {
      return {
        reply: {
          ok: false,
          reason: 'not-found',
          message: list.length ? `Only ${list.length} match(es) for index ${index}.` : 'Nothing visible matches.',
          candidates: list.length ? list.slice(0, 8).map((c) => describe(c.el))
            : suggestions(spec.name || spec.text || spec.selector || ''),
        },
      };
    }
    // matches counts the candidates as good as the best one, so a prefix hit does not count
    // against an exact one; others counts the weaker ones.
    const matches = list.filter((c) => c.score === list[0].score).length;
    return { el: pick.el, score: pick.score, matches, others: list.length - matches };
  }

  /**
   * Shows the pointer. target: a CSS selector string, an Element, or one of
   * { selector } | { role, name } | { text } | { element } | { x, y } (viewport CSS pixels),
   * each with an optional index for the nth match.
   * options: { label, style: 'finger' | 'cursor', ttl (ms, 0 = until cleared), color,
   * highlight (outline the element), scroll, dismissOnClick }.
   * Returns a plain object the agent can read: ok, id, matched, matches, others, rect, point,
   * or reason + candidates.
   */
  function point(target, options) {
    const spec = normalizeTarget(target);
    const opts = withDefaults(options);
    // A new step starts clean: the last pointer goes, and so does what it ended with.
    end('replaced');
    ended = null;
    let el = null;
    let pt = null;
    let counts = { matches: 1, others: 0 };
    let found = 0;
    if (typeof spec.x === 'number' && typeof spec.y === 'number') {
      pt = { x: spec.x, y: spec.y };
    } else {
      const r = resolve(spec);
      if (r.reply) {
        return r.reply;
      }
      el = r.el;
      found = r.score;
      counts = { matches: r.matches, others: r.others };
      if (opts.scroll) {
        const box = el.getBoundingClientRect();
        if (box.top < 0 || box.left < 0 || box.bottom > window.innerHeight || box.right > window.innerWidth) {
          el.scrollIntoView({ block: 'center', inline: 'nearest', behavior: 'instant' });
        }
      }
    }
    const a = {
      id: nextId++, spec, opts, el, score: found, point: pt, parts: buildHost(opts),
      raf: 0, timer: 0, topLayer: new Set(), last: null, lastLookup: 0, error: null,
    };
    // pointerdown ends it as the mouse goes down; click also covers Enter and Space on a button.
    a.onHit = (e) => {
      if (opts.dismissOnClick && active === a && isHit(a, e)) {
        setTimeout(() => { if (active === a) { end('clicked'); } }, 0);
      }
    };
    a.onKey = (e) => { if (e.key === 'Escape' && active === a) { end('escape'); } };
    window.addEventListener('pointerdown', a.onHit, true);
    window.addEventListener('click', a.onHit, true);
    window.addEventListener('keydown', a.onKey, true);
    if (opts.ttl > 0) {
      a.timer = setTimeout(() => { if (active === a) { end('timeout'); } }, opts.ttl);
    }
    active = a;
    document.body.appendChild(a.parts.host);
    raise(a);
    a.topLayer = topLayer(a);
    place(a, performance.now());
    a.raf = requestAnimationFrame(tick);
    const rect = el ? el.getBoundingClientRect() : null;
    return {
      ok: true,
      id: a.id,
      matched: el ? describe(el) : `point ${pt.x},${pt.y}`,
      ...counts,
      rect: rect && { x: Math.round(rect.x), y: Math.round(rect.y), width: Math.round(rect.width), height: Math.round(rect.height) },
      point: a.last,
      ttl: opts.ttl,
    };
  }

  /**
   * What is showing now. When nothing is, ended says how the last pointer went away (null after
   * a point call that failed), so an agent can tell whether the person clicked it.
   */
  function status() {
    const a = active;
    if (!a) {
      return { showing: false, ended };
    }
    const reply = { showing: !a.parts.hand.hidden, id: a.id, matched: describe(a.el || document.body), point: a.last };
    if (!a.el) {
      reply.matched = 'point';
    }
    if (a.error) {
      reply.error = a.error;
    }
    return reply;
  }

  window.agentPointer = Object.freeze({ version: VERSION, point, clear, status });
  return `agent-pointer ${VERSION} loaded`;
})();
