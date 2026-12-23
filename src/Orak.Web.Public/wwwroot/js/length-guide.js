// "How much do I need?" on the page of a product (METRE-PICKER.md §5 and §6). It only suggests: the length goes into the
// field of the quantity, which quantity.js and the server check like any other. All sizes are in centimetres.
(() => {
  const guide = document.querySelector("[data-guide]");
  const opener = document.querySelector("[data-guide-open]");
  const field = document.querySelector("[data-quantity]");
  const { dataset } = guide;
  const find = (selector) => guide.querySelector(selector);
  const numbers = new Intl.NumberFormat("fa-IR", { maximumFractionDigits: 2 });
  const fill = (template, ...values) => values.reduce((text, value, i) => text.replace(`{${i}}`, value), template);
  const calm = matchMedia("(prefers-reduced-motion: reduce)");

  // What is allowed for hems and seams.
  const CURTAIN_HEM = 30, CURTAIN_SIDES = 20, CURTAIN_SEAM = 6;
  const TABLE_HEM = 6, TABLE_SEAM = 4, SMALLEST_DROP = 10;

  // The whole number that was typed, or 0.
  const read = (name) => {
    const text = Array.from(find(`[name="guide-${name}"]`).value.trim(), (character) => {
      const code = character.charCodeAt(0);
      return (code >= 0x660 && code <= 0x669) || (code >= 0x6f0 && code <= 0x6f9) ? String(code & 15) : character;
    }).join("");
    return /^\d{1,4}$/.test(text) ? Number(text) : 0;
  };
  const chosen = (name) => find(`[name="guide-${name}"]:checked`);
  const topic = () => chosen("topic")?.value ?? find("[data-topic]").dataset.topic;
  const fabricWidth = () => Number(dataset.width) || read("width");

  // In hundredths of a metre, as in quantity.js: up to the next length that is sold, never down.
  const [min, step, available] = [dataset.min, dataset.step, dataset.available].map((n) => Math.round(Number(n) * 100));
  const sold = (centimetres) => min + Math.max(0, Math.ceil((centimetres - min) / step - 1e-6)) * step;
  const write = (centimetres) => numbers.format(centimetres / 100);
  const patterned = () => (find('[name="guide-pattern"]').checked ? 1 + Number(dataset.pattern) / 100 : 1);

  // Each gives the length and why, or null while a size is missing.
  const reckon = {
    Garment: () => {
      const [garment, size, width] = [chosen("garment"), chosen("size"), fabricWidth()];
      if (width < 50) {
        return null;
      }
      const [narrow, wide] = [garment.dataset.narrow, garment.dataset.wide].map(Number);
      const metres = width < 110 ? (narrow * 110) / width : narrow + (wide - narrow) * Math.min(1, (width - 110) / 40);
      return {
        length: metres * 100 * (1 + Number(size.dataset.percent) / 100) * patterned(),
        why: [
          fill(dataset.whyGarment, garment.parentElement.textContent.trim(), size.parentElement.textContent.trim(), numbers.format(width)),
          dataset.estimate,
        ],
      };
    },
    Curtain: () => {
      const [window, height, width] = [read("window"), read("height"), fabricWidth()];
      if (window < 30 || height < 30 || width < 50) {
        return null;
      }
      const tall = height + CURTAIN_HEM;
      const across = window * Number(chosen("fullness").value) + CURTAIN_SIDES;
      if (width >= tall) {
        return { length: across * patterned(), why: [dataset.whyCurtainWhole] };
      }
      const pieces = Math.ceil(across / (width - CURTAIN_SEAM));
      return {
        length: pieces * tall * patterned(),
        why: [pieces === 1 ? fill(dataset.whyCurtainOne, numbers.format(tall)) : fill(dataset.whyCurtainPieces, numbers.format(pieces), numbers.format(tall))],
      };
    },
    Tablecloth: () => {
      const [long, wide, width] = [read("long"), read("wide"), fabricWidth()];
      if (long < 20 || wide < 20 || width < 50) {
        return null;
      }
      const drop = Number(chosen("drop").value);
      const [small, big] = [long, wide].map((side) => side + 2 * drop + TABLE_HEM).sort((a, b) => a - b);
      if (small <= width) {
        return { length: big <= width ? small : big, why: [dataset.whyTableWhole] };
      }
      const joined = (side, other) => Math.ceil(side / (width - TABLE_SEAM)) * other;

      // The drop with which the same table needs no seam, when there is a sensible one.
      const seamless = Math.floor((width - TABLE_HEM - Math.min(long, wide)) / 2);
      const tip = fill(dataset.tipDrop, numbers.format(seamless), write(sold(Math.max(long, wide) + 2 * seamless + TABLE_HEM)));
      return {
        length: Math.min(joined(small, big), joined(big, small)),
        why: seamless >= SMALLEST_DROP ? [dataset.whyTableSeam, tip] : [dataset.whyTableSeam],
      };
    },
  };

  // The thing itself, as wide and as high as the numbers say, in the colour of the fabric.
  const draw = {
    Curtain: () => {
      const [window, height, fullness] = [read("window"), read("height"), Number(chosen("fullness").value)];
      const w = Math.min(230, Math.max(80, window * 0.62)), h = Math.min(130, Math.max(60, height * 0.48));
      const x = 170 - w / 2, folds = Math.max(2, Math.round((w * fullness) / 26)), one = w / folds;
      const wave = (width) => Array.from({ length: folds }, (_, i) => `q${width / 2} ${i % 2 ? -5 : 5} ${width} 0`).join("");
      const lines = Array.from({ length: folds - 1 }, (_, i) => `M${x + one * (i + 1)} 22v${h}`).join("");
      return `<path class="guide__rail" d="M${x - 12} 18h${w + 24}"/><path class="guide__cloth" d="M${x} 22${wave(one)}V${22 + h}${wave(-one)}Z"/>`
        + `<path class="guide__fold" d="${lines}"/>`
        + `<path class="guide__size" d="M${x} ${h + 42}h${w}M${x} ${h + 37}v10M${x + w} ${h + 37}v10M${x + w + 22} 22v${h}m-5 0h10M${x + w + 17} 22h10"/>`
        + `<text x="170" y="${h + 62}">${numbers.format(window)}</text><text x="${x + w + 46}" y="${26 + h / 2}">${numbers.format(height)}</text>`;
    },
    Tablecloth: () => {
      const [long, wide, hang] = [read("long"), read("wide"), Number(chosen("drop").value)];
      const scale = 180 / Math.max(long + 2 * hang, (wide + 2 * hang) * 1.55, 60);
      const [w, h, d] = [long, wide, hang].map((size) => size * scale);
      const [left, top] = [170 - w / 2, 74 - h / 2], [right, bottom] = [left + w + d, top + h + d];
      return `<rect class="guide__cloth" x="${left - d}" y="${top - d}" width="${w + 2 * d}" height="${h + 2 * d}" rx="3"/>`
        + `<rect class="guide__table" x="${left}" y="${top}" width="${w}" height="${h}" rx="2"/>`
        + `<path class="guide__size" d="M${left} ${bottom + 14}h${w}m0 -5v10M${left} ${bottom + 9}v10M${right + 14} ${top}v${h}m-5 0h10M${right + 9} ${top}h10"/>`
        + `<text x="170" y="${bottom + 35}">${numbers.format(long)}</text><text x="${right + 36}" y="79">${numbers.format(wide)}</text>`;
    },
  };

  let length = 0;
  const show = () => {
    const current = topic();
    guide.querySelectorAll("[data-topic]").forEach((section) => {
      section.hidden = section.dataset.topic !== current;
    });
    find("[data-pattern-choice]").hidden = current === "Tablecloth";
    const picture = find(`[data-topic="${current}"] [data-picture]`);
    if (picture) {
      picture.innerHTML = draw[current](); // Numbers only.
    }

    const found = reckon[current]();
    length = found ? sold(found.length) : 0;
    const isShort = length > available;
    find("[data-result]").textContent = found ? fill(dataset.about, write(length)) : "\u2014";
    find("[data-amount-text]").textContent = found ? fill(dataset.amount, numbers.format(Math.round((globalThis.priceAt(dataset, length) * length) / 100))) : "";

    // Never less than what is needed: with too little of it there is nothing to choose, only other ways.
    const others = find("[data-others]");
    let offered = 0;
    others?.querySelectorAll("li").forEach((item) => {
      const isEnough = isShort && Number(item.firstElementChild.dataset.available) * 100 >= length;
      offered += isEnough ? 1 : 0;
      item.hidden = !isEnough || offered > 4;
    });
    if (others) {
      others.hidden = offered === 0;
    }
    const ask = find("[data-ask]");
    if (ask) {
      ask.hidden = !isShort || offered > 0;
    }
    const why = find("[data-why]");
    why.classList.toggle("guide__short", isShort);
    why.textContent = !found ? dataset.measures
      : isShort ? `${fill(dataset.short, write(available))} ${offered > 0 ? dataset.shortOthers : dataset.shortAsk}`
      : found.why.join(" ");
    const take = find("[data-take-button]");
    take.hidden = !found || isShort;
    take.textContent = fill(dataset.take, write(length));
  };

  const leave = (then) => {
    const close = () => {
      guide.classList.remove("guide--leaving");
      guide.close();
      then?.();
    };
    if (calm.matches) {
      close();
    } else {
      guide.classList.add("guide--leaving");
      setTimeout(close, 190);
    }
  };

  const color = dataset.color || "#cfc4ae";
  const [red, green, blue] = [1, 3, 5].map((i) => parseInt(color.slice(i, i + 2), 16));
  guide.style.setProperty("--cloth", color);
  guide.style.setProperty("--cloth-line", red * 0.3 + green * 0.59 + blue * 0.11 < 90 ? "#a9adb0" : "#22262a");

  opener.hidden = false;
  opener.addEventListener("click", () => {
    show();
    guide.showModal();
  });
  guide.addEventListener("change", show);
  guide.addEventListener("input", show);
  find("[data-close]").addEventListener("click", () => leave());
  guide.addEventListener("cancel", (event) => {
    event.preventDefault();
    leave();
  });
  guide.addEventListener("click", (event) => {
    if (event.target === guide) {
      leave();
    }
  });
  find("[data-ask]")?.addEventListener("click", () => guide.close());

  // The other colour is another page, which starts with this length.
  find("[data-others]")?.addEventListener("click", (event) => {
    const link = event.target.closest("a");
    if (link) {
      event.preventDefault();
      const address = new URL(link.href);
      address.searchParams.set("quantity", String(length / 100));
      address.hash = "colors";
      location.assign(address);
    }
  });

  find("[data-take-button]").addEventListener("click", () => leave(() => {
    field.scrollIntoView({ block: "center", behavior: calm.matches ? "instant" : "smooth" });
    setTimeout(() => field.dispatchEvent(new CustomEvent("length", { detail: length / 100 })), calm.matches ? 0 : 260);
  }));
})();
