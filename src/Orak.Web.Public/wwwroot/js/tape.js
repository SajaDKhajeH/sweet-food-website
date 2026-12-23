// The tape measure on the page of a product (METRE-PICKER.md): a fixed needle, and below it a tape with cloth on it that
// slides. It only draws and moves; quantity.js, which comes after it, owns the number. All lengths are in metres, zero is
// on the right and the tape grows to the left.
globalThis.createTape = (canvas, { min, step, max, value, color, onValue, onGrab, onStep }) => {
  const ctx = canvas.getContext("2d");
  const calm = matchMedia("(prefers-reduced-motion: reduce)");
  const TOP = 24, TAPE = 54, CLOTH = 62, HEIGHT = 172;
  const style = getComputedStyle(canvas);
  const token = (name) => style.getPropertyValue(name).trim();
  const ink = token("--tape-ink"), red = token("--tape-red");
  let needle, hole;
  const readTheme = () => { needle = token("--color-primary"); hole = token("--color-on-primary"); };
  readTheme();
  const [light, plain, dark] = ["--tape-light", "--tape", "--tape-dark"].map(token);
  const digits = new Intl.NumberFormat("fa-IR", { useGrouping: false });

  // Of a metre on the screen: what is chosen by a small movement needs more room.
  const scale = step >= 0.25 ? 160 : step >= 0.1 ? 180 : 240;
  let width = 0, dpr = 1, frame = 0, last = 0;
  let pos = value, speed = 0, mode = "rest", spring = null, target = value;
  let hinting = false;
  let sway = 0, swaySpeed = 0, ripple = 0, phase = 0, grip = 0;
  let cut = 1, snip = null;                       // 0 = whole cloth, 1 = cut at the needle

  const clamp = (n, low, high) => Math.min(high, Math.max(low, n));
  const snap = (m) => {
    const steps = Math.round((clamp(m, min, max) - min) / step);
    return Math.round(Math.min(max, min + steps * step) * 100) / 100;
  };

  // One spring for every movement that nobody holds: it starts with the speed the finger had and never swings.
  const glide = (to, stiffness) => {
    target = to;
    if (calm.matches) {
      pos = to; speed = 0; mode = "rest"; cut = 1; snip = null; report(); draw();
      return;
    }
    spring = { to, a: pos - to, b: speed + stiffness * (pos - to), w: stiffness, start: performance.now() };
    mode = "glide";
    wake();
  };

  // Where the tape would stop by itself, moved to the nearest length that can be bought. That is known at release.
  const release = () => {
    const free = pos + speed * 0.32;
    const outside = free < min || free > max;
    glide(snap(free), outside ? 13 : Math.abs(speed) < 0.4 ? 12 : 5.2);
  };

  const report = () => {
    const next = snap(pos);
    if (next !== value && !hinting) {
      value = next;
      onValue(value);
      if (mode === "drag") onStep();
    }
  };

  const wake = () => {
    if (!frame) {
      last = performance.now();
      frame = requestAnimationFrame(tick);
    }
  };

  const tick = (now) => {
    const dt = Math.min(0.032, Math.max(0.001, (now - last) / 1000));
    last = now;
    if (mode === "glide") {
      const t = Math.max(0, (now - spring.start) / 1000), e = Math.exp(-spring.w * t);
      pos = spring.to + (spring.a + spring.b * t) * e;
      speed = (spring.b - spring.w * (spring.a + spring.b * t)) * e;
      if (Math.abs(pos - spring.to) * scale < 0.4 && Math.abs(speed) * scale < 6) {
        pos = spring.to; speed = 0; mode = "rest"; hinting = false;
        snip = max - pos > 0.001 ? { start: now + 60 } : null;
      }
      report();
    } else if (mode === "drag" && now - lastMove > 70) {
      speed = 0;
    }

    // The cloth hangs from the tape, so it comes a little later and swings once or twice when the tape stops.
    const px = speed * scale;
    swaySpeed += ((-clamp(px * 0.016, -20, 20) - sway) * 210 - swaySpeed * 8) * dt;
    sway += swaySpeed * dt;
    ripple += (Math.min(5, Math.abs(px) * 0.007) - ripple) * Math.min(1, dt * 9);
    phase += px * dt * 0.02;
    grip += ((mode === "drag" ? 1 : 0) - grip) * Math.min(1, dt * 16);
    if (mode !== "rest") cut = Math.max(0, cut - dt * 8);
    if (snip && now >= snip.start) {
      cut = Math.min(1, (now - snip.start) / 320);
      if (now - snip.start > 620) snip = null;
    }
    draw(now);
    const still = mode === "rest" && !snip && grip < 0.01
      && Math.abs(sway) < 0.15 && Math.abs(swaySpeed) < 1 && ripple < 0.05;
    if (still) { sway = ripple = swaySpeed = 0; draw(now); }
    frame = still ? 0 : requestAnimationFrame(tick);
  };

  // ---- drawing ----
  let weave;
  const makeWeave = () => {
    const tile = document.createElement("canvas");
    tile.width = tile.height = 6 * dpr;
    const t = tile.getContext("2d");
    t.scale(dpr, dpr);
    t.fillStyle = "rgb(255 255 255 / 13%)";
    t.fillRect(0, 0, 3, 1.5); t.fillRect(3, 3, 3, 1.5);
    t.fillStyle = "rgb(0 0 0 / 11%)";
    t.fillRect(3, 0, 1.5, 3); t.fillRect(0, 3, 1.5, 3);
    weave = ctx.createPattern(tile, "repeat");
  };
  const fold = (m) => 0.62 * Math.sin(m * 8 + 0.9 * Math.sin(m * 2.7)) + 0.24 * Math.sin(m * 19 + 1.3);

  const cloth = (left, right, shift, alpha) => {
    if (right - left < 0.5 || right < -40 || left > width + 40) return;
    const y = TOP + TAPE - 5, bottom = y + CLOTH;
    const hem = (x) => bottom + Math.sin(x * 0.045 + phase) * (1.2 + ripple) + shift * 0.35;
    const a = Math.max(left, -40), b = Math.min(right, width + 40);
    ctx.save();
    ctx.globalAlpha = alpha;
    ctx.translate(-shift, 0);
    ctx.beginPath();
    ctx.moveTo(a, y);
    ctx.lineTo(b, y);
    ctx.quadraticCurveTo(b + sway * 0.35, y + CLOTH * 0.55, b + sway, hem(b));
    for (let x = b; x > a; x -= 8) ctx.lineTo(x + sway, hem(x));
    ctx.lineTo(a + sway, hem(a));
    ctx.quadraticCurveTo(a + sway * 0.35, y + CLOTH * 0.55, a, y);
    ctx.closePath();
    ctx.clip();
    ctx.fillStyle = color;
    ctx.fillRect(a - 30, y, b - a + 60, CLOTH + 14);

    ctx.save();
    ctx.transform(1, 0, sway / CLOTH, 1, -sway * y / CLOTH, 0);
    const deep = 1 + ripple * 0.12;
    for (let x = a - 28; x < b + 28; x += 3) {
      const f = fold(pos + (width / 2 - x) / scale) * deep;
      ctx.fillStyle = f > 0 ? `rgb(255 255 255 / ${f * 0.2})` : `rgb(0 0 0 / ${-f * 0.24})`;
      ctx.fillRect(x, y, 3.3, CLOTH + 14);
    }
    ctx.translate((pos * scale) % 6, 0);
    ctx.scale(1 / dpr, 1 / dpr);
    ctx.fillStyle = weave;
    ctx.fillRect((a - 40) * dpr, y * dpr, (b - a + 80) * dpr, (CLOTH + 14) * dpr);
    ctx.restore();

    const shade = ctx.createLinearGradient(0, y, 0, bottom + 6);
    shade.addColorStop(0, "rgb(0 0 0 / 34%)");
    shade.addColorStop(0.24, "rgb(0 0 0 / 0%)");
    shade.addColorStop(0.8, "rgb(0 0 0 / 0%)");
    shade.addColorStop(1, "rgb(0 0 0 / 16%)");
    ctx.fillStyle = shade;
    ctx.fillRect(a - 30, y, b - a + 60, CLOTH + 14);
    ctx.restore();
  };

  const scissors = (x, y, open) => {
    ctx.save();
    ctx.translate(x, y);
    ctx.strokeStyle = needle;
    ctx.fillStyle = needle;
    ctx.lineWidth = 2;
    ctx.lineCap = "round";
    for (const side of [-1, 1]) {
      ctx.save();
      ctx.rotate(side * open);
      ctx.beginPath();
      ctx.moveTo(0, 2);
      ctx.lineTo(side * 1.1, -13);
      ctx.stroke();
      ctx.beginPath();
      ctx.moveTo(0, 0);
      ctx.lineTo(-side * 3.4, 6.5);
      ctx.stroke();
      ctx.beginPath();
      ctx.ellipse(-side * 5, 10.4, 3.4, 4.3, side * 0.35, 0, Math.PI * 2);
      ctx.stroke();
      ctx.restore();
    }
    ctx.beginPath();
    ctx.arc(0, 0, 1.6, 0, Math.PI * 2);
    ctx.fill();
    ctx.restore();
  };

  const draw = (now = performance.now()) => {
    if (!width) return;
    const cx = width / 2, x = (m) => cx + (pos - m) * scale;
    const zero = x(0), end = x(max), tapeEnd = TOP + TAPE;
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
    ctx.clearRect(0, 0, width, HEIGHT);

    // What is bought hangs on the right of the needle; the rest of the roll is on the left.
    const ease = cut * cut * (3 - 2 * cut);
    cloth(end, cx, ease * 7, 0.62 - ease * 0.3);
    cloth(cx, zero, 0, 1);

    // The tape
    const start = -20, stop = Math.min(width + 20, zero);
    if (stop > start) {
      ctx.save();
      ctx.beginPath();
      ctx.roundRect(start, TOP, stop - start, TAPE, [0, 5, 5, 0]);
      ctx.clip();
      const gloss = ctx.createLinearGradient(0, TOP, 0, tapeEnd);
      gloss.addColorStop(0, light);
      gloss.addColorStop(0.35, plain);
      gloss.addColorStop(1, dark);
      ctx.fillStyle = gloss;
      ctx.fillRect(start, TOP, stop - start, TAPE);

      ctx.fillStyle = "rgb(255 255 255 / 34%)";           // not chosen
      ctx.fillRect(start, TOP, cx - start, TAPE);
      if (end > 0) {                                        // not in stock
        ctx.fillStyle = "rgb(255 255 255 / 50%)";
        ctx.fillRect(start, TOP, end - start, TAPE);
        ctx.strokeStyle = "rgb(0 0 0 / 14%)";
        ctx.lineWidth = 1;
        for (let h = end; h > start - TAPE; h -= 9) {
          ctx.beginPath(); ctx.moveTo(h, TOP); ctx.lineTo(h - TAPE, tapeEnd); ctx.stroke();
        }
      }
      const minor = step < 0.1 ? 0.05 : 0.1;
      const first = Math.max(0, Math.floor((pos - (width - cx + 30) / scale) / minor));
      const lastTick = Math.ceil((pos + (cx + 30) / scale) / minor);
      ctx.textAlign = "center";
      for (let i = first; i <= lastTick; i++) {
        const m = Math.round(i * minor * 100) / 100, at = x(m), cm = Math.round(m * 100);
        const whole = cm % 100 === 0, half = cm % 50 === 0, tenth = cm % 10 === 0;
        const sold = m >= min - 0.001 && Math.abs((m - min) / step - Math.round((m - min) / step)) < 0.01;
        if (!m || m > max + 0.001) continue;
        ctx.globalAlpha = (at < cx - 1 ? 0.6 : 1) * (sold || whole ? 1 : 0.5);
        ctx.fillStyle = ink;
        const w = whole ? 2 : 1.25;
        ctx.fillRect(at - w / 2, TOP, w, whole ? 20 : half ? 15 : tenth ? 9 : 5);
        if (whole) {
          ctx.fillStyle = red;
          ctx.font = "800 21px Vazirmatn, sans-serif";
          ctx.fillText(digits.format(m), at, TOP + 43);
        } else if (half) {
          ctx.font = "600 12px Vazirmatn, sans-serif";
          ctx.fillText(digits.format(50), at, TOP + 40);
        }
      }
      ctx.globalAlpha = 1;
      if (end > 30) {
        ctx.fillStyle = ink;
        ctx.font = "600 13px Vazirmatn, sans-serif";
        ctx.fillText(canvas.dataset.end, end - 62, TOP + 32);
      }
      ctx.fillStyle = "rgb(0 0 0 / 16%)";
      ctx.fillRect(start, TOP, stop - start, 1);
      ctx.fillRect(start, tapeEnd - 1, stop - start, 1);
      const brass = ctx.createLinearGradient(zero - 11, 0, zero, 0);    // the metal tip
      brass.addColorStop(0, "#8d7440"); brass.addColorStop(0.4, "#e9d59a"); brass.addColorStop(1, "#a68a4e");
      ctx.fillStyle = brass;
      ctx.fillRect(zero - 11, TOP, 11, TAPE);
      ctx.fillStyle = "rgb(0 0 0 / 35%)";
      ctx.beginPath(); ctx.arc(zero - 5.5, TOP + TAPE / 2, 1.8, 0, 7); ctx.fill();
      ctx.restore();
    }

    // The needle and the line of the cut
    ctx.strokeStyle = needle;
    ctx.fillStyle = needle;
    if (max - pos > 0.001) {
      ctx.lineWidth = 1.5;
      ctx.setLineDash([4, 4]);
      ctx.globalAlpha = 0.85 * (1 - ease);
      ctx.beginPath(); ctx.moveTo(cx, tapeEnd + 2); ctx.lineTo(cx, tapeEnd + CLOTH - 6); ctx.stroke();
      ctx.setLineDash([]);
      ctx.globalAlpha = 1;
    }
    ctx.fillRect(cx - 1.25, TOP - 6, 2.5, 28);
    const size = 6.5 + grip * 2;
    ctx.beginPath();
    ctx.arc(cx, TOP - 12, size, 0, Math.PI * 2);
    ctx.fill();
    ctx.beginPath();
    ctx.moveTo(cx - size * 0.86, TOP - 9); ctx.lineTo(cx + size * 0.86, TOP - 9); ctx.lineTo(cx, TOP + 2);
    ctx.fill();
    ctx.fillStyle = hole;
    ctx.beginPath(); ctx.arc(cx, TOP - 12, 2.2, 0, 7); ctx.fill();

    const home = HEIGHT - 16;
    let at = home, open = 0.3;
    if (snip && now >= snip.start) {
      const t = (now - snip.start) / 320;
      if (t < 1) {
        const p = t * t * (3 - 2 * t);
        at = home - p * (CLOTH + 4);
        open = 0.12 + 0.3 * Math.abs(Math.cos(t * Math.PI * 2));
      } else {
        const p = Math.min(1, (t - 1) / 0.94);
        at = home - (1 - p * (2 - p)) * (CLOTH + 4);
        open = 0.12 + 0.18 * p;
      }
    }
    scissors(cx, at, open);
  };

  // ---- hand ----
  let pointer = null, startX = 0, startTime = 0, caught = false, lastX = 0, lastMove = 0, moved = false, raw = 0, trail = [];
  const soft = (m) => {
    const over = m < min ? m - min : m > max ? m - max : 0;
    return over ? clamp(m, min, max) + Math.sign(over) * 0.55 * (1 - 1 / (Math.abs(over) * 0.9 + 1)) : m;
  };
  canvas.addEventListener("pointerdown", (event) => {
    if (pointer !== null || event.button > 0) return;
    pointer = event.pointerId;
    canvas.setPointerCapture(pointer);
    caught = mode === "glide" && Math.abs(speed) * scale > 40;
    startX = lastX = event.clientX;
    startTime = lastMove = event.timeStamp;
    moved = false; raw = pos; speed = 0; trail = [[startTime, startX]]; mode = "drag"; snip = null; hinting = false;
    canvas.classList.add("is-held");
    onGrab();
    wake();
  });
  canvas.addEventListener("pointermove", (event) => {
    if (event.pointerId !== pointer) return;
    const now = event.timeStamp;                               // when the finger moved, not when we heard of it
    if (Math.abs(event.clientX - startX) > 5) moved = true;
    raw += (event.clientX - lastX) / scale;
    lastX = event.clientX;
    lastMove = now;
    pos = soft(raw);
    trail.push([now, lastX]);
    while (trail.length > 2 && now - trail[0][0] > 90) trail.shift();
    speed = pace();
    report();
  });
  const pace = () => {
    const time = (trail.at(-1)[0] - trail[0][0]) / 1000;
    return time > 0.005 ? clamp((lastX - trail[0][1]) / scale / time, -26, 26) : 0;
  };
  const drop = (event) => {
    if (event.pointerId !== pointer) return;
    pointer = null;
    canvas.classList.remove("is-held");
    const now = event.timeStamp;
    speed = now - lastMove > 70 ? 0 : pace();                  // held still before letting go: no throw
    if (!moved && !caught && event.type === "pointerup" && now - startTime < 350) {
      const box = canvas.getBoundingClientRect();              // a tap on the tape goes there
      speed = 0;
      glide(snap(pos + (box.left + width / 2 - event.clientX) / scale), 9);
    } else {
      release();
    }
  };
  canvas.addEventListener("pointerup", drop);
  canvas.addEventListener("pointercancel", drop);

  // A trackpad that moves sideways moves the tape; up and down stays with the page.
  let wheelEnd;
  canvas.addEventListener("wheel", (event) => {
    if (Math.abs(event.deltaX) <= Math.abs(event.deltaY)) return;
    event.preventDefault();
    if (mode !== "wheel") { raw = pos; mode = "wheel"; snip = null; }
    raw = clamp(raw - event.deltaX / scale, min - 0.4, max + 0.4);
    pos = soft(raw);
    report();
    wake();
    clearTimeout(wheelEnd);
    wheelEnd = setTimeout(() => { speed = 0; if (mode === "wheel") glide(snap(pos), 12); }, 130);
  }, { passive: false });

  document.addEventListener("themechange", () => {
    readTheme();
    draw();
  });

  const size = new ResizeObserver(() => {
    width = canvas.clientWidth;
    dpr = Math.min(3, devicePixelRatio || 1);
    canvas.width = Math.round(width * dpr);
    canvas.height = Math.round(HEIGHT * dpr);
    makeWeave();
    draw();
  });
  size.observe(canvas);
  document.fonts?.load("800 21px Vazirmatn", "\u06f1").then(() => draw());

  return {
    // Where it goes; the page asks before it has arrived.
    get target() { return mode === "glide" && !hinting ? target : value; },
    get value() { return value; },
    get isHeld() { return mode === "drag" || mode === "wheel"; },
    go(to, stiffness = 8.5) { snip = null; hinting = false; glide(snap(to), stiffness); },
    // Shows once that the tape can be pulled.
    hint() {
      if (mode !== "rest" || calm.matches) return;
      hinting = true;
      speed = 4;
      glide(value, 7);
    },
  };
};
