(() => {
  const root = document.documentElement;
  const scenes = [...document.querySelectorAll('.scene')];

  // A scene's step is its only state: every drawn element derives from it. A video recorder can call huddleStep.
  const setStep = (scene, n) => {
    if (scene.dataset.step === String(n)) return;
    scene.dataset.step = n;
    const steps = scene.querySelectorAll('.step');
    steps.forEach((s, i) => s.classList.toggle('cur', i === n));
    scene.style.setProperty('--d', (n + 1) / steps.length);
    scene.style.setProperty('--p', n / Math.max(1, steps.length - 1));
    scene.querySelectorAll('[data-pos]').forEach(el => {
      // A card given fewer positions than the scene has steps stays where its last one put it.
      const pos = el.dataset.pos.trim().split(/\s+/);
      const [c, r] = pos[Math.min(n, pos.length - 1)].split(',');
      el.style.setProperty('--c', c);
      el.style.setProperty('--r', r);
    });
    scene.querySelectorAll('[data-from]').forEach(el => {
      el.classList.toggle('on', n >= +el.dataset.from && n <= +(el.dataset.to ?? Infinity));
      if (el.dataset.hot) el.classList.toggle('hot', n >= +el.dataset.hot);
    });
  };
  window.huddleStep = (i, n) => setStep(scenes[i], n);

  const phone = matchMedia('(max-width:860px)');
  scenes.forEach(scene => {
    const steps = [...scene.querySelectorAll('.step')];
    scene.querySelectorAll('li[data-from]').forEach((li, i) => li.style.setProperty('--i', i));
    setStep(scene, 0);
    // On a phone the stage covers the top, so a step starts when its text is readable below it.
    let io;
    const watch = () => {
      io?.disconnect();
      io = new IntersectionObserver(es => es.forEach(e => e.isIntersecting && setStep(scene, steps.indexOf(e.target))),
        { rootMargin: phone.matches ? '-76% 0px -23% 0px' : '-55% 0px -44% 0px' });
      steps.forEach(s => io.observe(s));
    };
    watch();
    phone.addEventListener('change', watch);
  });

  const rev = new IntersectionObserver(es => es.forEach(e => {
    if (e.isIntersecting) { e.target.classList.add('in'); rev.unobserve(e.target); }
  }), { threshold: .12 });
  document.querySelectorAll('.reveal').forEach(el => rev.observe(el));

  let queued = false;
  const onScroll = () => {
    queued = false;
    root.style.setProperty('--page', scrollY / Math.max(1, root.scrollHeight - innerHeight));
  };
  addEventListener('scroll', () => { if (!queued) { queued = true; requestAnimationFrame(onScroll); } }, { passive: true });

  const motion = document.querySelector('.motion');
  motion?.addEventListener('click', () => {
    motion.setAttribute('aria-pressed', root.classList.toggle('paused'));
  });

  const answer = document.querySelector('.answer');
  const chips = [...document.querySelectorAll('.chips button')];
  const pick = c => {
    if (!answer || !c) return;
    chips.forEach(b => b.setAttribute('aria-pressed', b === c));
    answer.querySelector('strong').textContent = c.dataset.t;
    answer.querySelector('.d').textContent = c.dataset.d;
    answer.querySelector('.r').textContent = c.dataset.r;
  };
  chips.forEach(c => c.addEventListener('click', () => {
    pick(c);
    // On a phone the answer sits below 26 chips: bring it into view.
    const r = answer.getBoundingClientRect();
    if (r.top < 0 || r.bottom > innerHeight) answer.scrollIntoView({ block: 'nearest', behavior: matchMedia('(prefers-reduced-motion:reduce)').matches ? 'auto' : 'smooth' });
  }));

  // The switch: one story or the other. The reader stays on the same beat of it.
  const anchorOf = () => {
    const all = [...document.querySelectorAll('main > section, footer')].filter(s => s.offsetParent !== null || s.getClientRects().length);
    return all.findLast(s => s.getBoundingClientRect().top <= innerHeight / 2);
  };
  const show = (path, keep) => {
    const here = keep ? anchorOf() : null;
    const top = here?.getBoundingClientRect().top ?? 0;
    root.dataset.path = path;
    document.querySelectorAll('[data-set]').forEach(b => b.setAttribute('aria-pressed', b.dataset.set === path));
    document.querySelectorAll('[data-life]').forEach(t => { t.textContent = t.dataset[path]; });
    pick(chips.find(c => c.dataset.first === path) ?? chips[0]);
    // Links to the other page open it on the same story.
    document.querySelectorAll('a[data-keep]').forEach(a => {
      const [file, hash] = a.getAttribute('href').split('#');
      a.setAttribute('href', file.split('?')[0] + (path === 'dev' ? '?for=dev' : '') + (hash ? '#' + hash : ''));
    });
    if (!here) { onScroll(); return; }
    let other = here.dataset.for && here.dataset.pair ? document.querySelector(`.scene[data-for="${path}"][data-pair="${here.dataset.pair}"]`) : here;
    // No partner: go on to the next section this story shows.
    if (!other) { other = here.nextElementSibling; while (other && !other.offsetParent) other = other.nextElementSibling; other ??= here; }
    // A paired scene starts at its first step; a shared section keeps its exact place.
    const y = other.getBoundingClientRect().top + scrollY - (other === here ? top : 0);
    scrollTo({ top: y, behavior: 'instant' });
    onScroll();
  };
  document.querySelectorAll('[data-set]').forEach(b => b.addEventListener('click', () => {
    const path = b.dataset.set, restart = b.classList.contains('other');
    if (path === root.dataset.path) return;
    show(path, !restart);
    if (restart) scrollTo({ top: 0, behavior: 'instant' });
    const url = new URL(location.href);
    path === 'dev' ? url.searchParams.set('for', 'dev') : url.searchParams.delete('for');
    url.hash = '';
    try { history.replaceState(null, '', url); } catch { /* A file:// page may refuse it; the switch still works. */ }
  }));
  show(root.dataset.path, false);

  document.querySelectorAll('pre:not(.md)').forEach(pre => {
    const b = document.createElement('button');
    b.className = 'copy'; b.type = 'button'; b.textContent = 'Copy';
    b.setAttribute('aria-live', 'polite');
    let reset;
    b.addEventListener('click', async () => {
      // A second click restarts the label's timer instead of an older one cutting it short.
      clearTimeout(reset);
      try { await navigator.clipboard.writeText(pre.textContent); b.textContent = 'Copied'; }
      catch {
        getSelection().selectAllChildren(pre);
        b.textContent = 'Selected: press Ctrl+C or ⌘C';
      }
      reset = setTimeout(() => { b.textContent = 'Copy'; }, 2600);
    });
    pre.after(b);
  });
})();
