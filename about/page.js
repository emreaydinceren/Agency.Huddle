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
    aim(scene, steps[n]);
  };
  window.huddleStep = (i, n) => setStep(scenes[i], n);

  // A real screen's camera. A step names the part of the picture it talks about as data-box="x y w h", in percent:
  // the camera centres that part and zooms until it nearly fills the frame, at most 2x, without showing past the
  // picture's edge. The spot marks the part: it hides, moves while hidden, and fades in once the camera arrives.
  // The boxes are measured tight to the text, so each gets a little room round it: about 12px of the 2048 x 1024 picture.
  const box = el => {
    const b = el?.dataset.box?.trim().split(/\s+/).map(Number);
    return b && [b[0] - .6, b[1] - 1.2, b[2] + 1.2, b[3] + 2.4];
  };
  const aim = (scene, step) => {
    const cam = scene.querySelector('.cam');
    if (!cam) return;
    const spot = cam.querySelector('.spot');
    const b = box(step);
    spot.classList.remove('on');
    if (!b) {
      cam.style.setProperty('--z', 1);
      cam.style.setProperty('--x', 0);
      cam.style.setProperty('--y', 0);
      return;
    }
    const [x, y, w, h] = b;
    const z = Math.min(2, Math.max(1, .8 / Math.max(w / 100, h / 100)));
    const edge = v => Math.min(0, Math.max(100 - 100 * z, v));
    cam.style.setProperty('--z', z);
    cam.style.setProperty('--x', edge(50 - (x + w / 2) * z));
    cam.style.setProperty('--y', edge(50 - (y + h / 2) * z));
    spot.style.cssText = `left:${x}%;top:${y}%;width:${w}%;height:${h}%`;
    void spot.offsetWidth;
    spot.classList.add('on');
  };

  const phone = matchMedia('(max-width:860px)');
  scenes.forEach(scene => {
    const steps = [...scene.querySelectorAll('.step')];
    scene.querySelectorAll('li[data-from]').forEach((li, i) => li.style.setProperty('--i', i));
    setStep(scene, 0);
    // On a phone the stage covers the top, so a step starts when its text is readable below it. A real screen's stage
    // is only as tall as the screen, so its steps start higher up.
    let io;
    const low = scene.querySelector('.screen') ? '-45% 0px -54% 0px' : '-76% 0px -23% 0px';
    const watch = () => {
      io?.disconnect();
      io = new IntersectionObserver(es => es.forEach(e => e.isIntersecting && setStep(scene, steps.indexOf(e.target))),
        { rootMargin: phone.matches ? low : '-55% 0px -44% 0px' });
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

  // Any real screen opens larger, to explore at your own pace. The parts its steps name become numbered spots that
  // say what they are; a click on the picture shows it at full size, to scroll or drag around. Previous and next go
  // through the pictures of the story on show. Without JavaScript the link simply opens the picture.
  const zoom = document.querySelector('.zoom');
  if (zoom) {
    const view = zoom.querySelector('.zview'), pic = zoom.querySelector('.zpic'), img = pic.querySelector('img');
    const spots = zoom.querySelector('.zspots'), note = zoom.querySelector('.znote'), title = zoom.querySelector('.ztitle');
    const hint = note.innerHTML;
    let shots = [], at = 0;
    const story = () => [...document.querySelectorAll('.screen img')].filter(i => i.closest('.scene').getClientRects().length);
    const tell = (button, step) => {
      spots.querySelectorAll('button').forEach(s => s.setAttribute('aria-pressed', s === button));
      const b = document.createElement('b'), p = document.createElement('span');
      b.textContent = step.querySelector('h2').textContent;
      p.textContent = [...step.querySelectorAll('p:not(.kicker)')].map(x => x.textContent).join(' ');
      note.replaceChildren(b, ' ', p);
    };
    const full = (on, e) => {
      const r = img.getBoundingClientRect(), v = view.getBoundingClientRect();
      const fx = e ? (e.clientX - r.left) / r.width : .5, fy = e ? (e.clientY - r.top) / r.height : .5;
      view.classList.toggle('full', on);
      img.title = on ? 'Click to fit the window' : 'Click to see it full size';
      if (on) {
        // Keep the point that was clicked under the pointer.
        view.scrollLeft = fx * pic.offsetWidth - (e ? e.clientX - v.left : v.width / 2);
        view.scrollTop = fy * pic.offsetHeight - (e ? e.clientY - v.top : v.height / 2);
      }
    };
    const show = i => {
      at = (i + shots.length) % shots.length;
      const shot = shots[at], scene = shot.closest('.scene');
      const steps = [...scene.querySelectorAll('.step')];
      img.src = shot.currentSrc || shot.src;
      img.alt = shot.alt;
      title.textContent = `${scene.getAttribute('aria-label')} · ${at + 1} of ${shots.length}`;
      // A stop with two pictures names some parts on each: only the steps that show this picture count.
      const from = +(shot.dataset.from ?? 0), to = +(shot.dataset.to ?? Infinity);
      let k = 0;
      spots.replaceChildren(...steps.flatMap((step, n) => {
        const b = box(step);
        if (!b || n < from || n > to) return [];
        const li = document.createElement('li'), button = document.createElement('button'), num = document.createElement('span');
        button.type = 'button';
        button.style.cssText = `left:${b[0]}%;top:${b[1]}%;width:${b[2]}%;height:${b[3]}%`;
        button.setAttribute('aria-pressed', 'false');
        button.setAttribute('aria-label', `${++k}. ${step.querySelector('h2').textContent}`);
        num.textContent = k;
        num.setAttribute('aria-hidden', 'true');
        button.append(num);
        button.addEventListener('click', e => { e.stopPropagation(); tell(button, step); });
        li.append(button);
        return [li];
      }));
      note.innerHTML = hint;
      full(false);
      view.scrollTo(0, 0);
    };
    document.querySelectorAll('a.screen').forEach(a => a.addEventListener('click', e => {
      if (e.ctrlKey || e.metaKey || e.shiftKey || e.button) return;
      e.preventDefault();
      shots = story();
      show(shots.indexOf(a.querySelector('img.on') ?? a.querySelector('img')));
      zoom.showModal();
      zoom.querySelector('.zclose').focus();
    }));
    zoom.querySelector('.zprev').addEventListener('click', () => show(at - 1));
    zoom.querySelector('.znext').addEventListener('click', () => show(at + 1));
    zoom.querySelector('.zclose').addEventListener('click', () => zoom.close());
    // A click on the backdrop lands on the dialog itself.
    zoom.addEventListener('click', e => { if (e.target === zoom) zoom.close(); });
    // With a mouse, a drag pans the full-size picture; a click without a drag switches between fit and full size.
    let drag = null;
    view.addEventListener('pointerdown', e => {
      if (e.pointerType !== 'mouse' || e.button || e.target.closest('.zspots')) return;
      drag = { x: e.clientX, y: e.clientY, l: view.scrollLeft, t: view.scrollTop, moved: false };
    });
    view.addEventListener('pointermove', e => {
      if (!drag || !view.classList.contains('full')) return;
      const dx = e.clientX - drag.x, dy = e.clientY - drag.y;
      if (Math.abs(dx) + Math.abs(dy) > 6) drag.moved = true;
      view.scrollLeft = drag.l - dx;
      view.scrollTop = drag.t - dy;
    });
    addEventListener('pointerup', () => { setTimeout(() => { drag = null; }); });
    img.addEventListener('click', e => { if (!drag?.moved) full(!view.classList.contains('full'), e); });
  }
})();
