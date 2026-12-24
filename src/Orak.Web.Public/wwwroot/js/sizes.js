// The sizes on the page of a garment: says that one has to be chosen, and "which size do I need?" (SHOP.md §12). It only
// suggests; the chart itself and the choice work without it. What is typed stays in the page.
(() => {
  const sizes = document.querySelector("[data-sizes]");
  const guide = document.querySelector("[data-size-guide]");
  const radios = Array.from(sizes.querySelectorAll("input"));
  const error = sizes.querySelector("[data-size-error]");
  const fill = (template, value) => template.replace("{0}", value);

  // In the language of the page and beside the sizes, where a browser would say it in its own.
  radios.forEach((radio) => {
    radio.addEventListener("invalid", (event) => {
      event.preventDefault();

      // Each of them is told, and the first one speaks for all.
      if (radio === radios.find((r) => !r.disabled)) {
        error.textContent = sizes.dataset.choose;
        error.hidden = false;
        sizes.scrollIntoView({ block: "center" });
        radio.focus({ preventScroll: true });
      }
    });
    radio.addEventListener("change", () => {
      error.hidden = true;
    });
  });

  if (!guide) {
    return;
  }
  const find = (selector) => guide.querySelector(selector);
  const open = (event) => {
    event.preventDefault();
    guide.showModal();
  };
  const close = (event) => {
    // Opened by its address, it is closed by one.
    if (guide.open) {
      event.preventDefault();
      guide.close();
    }
  };
  document.querySelectorAll("[data-size-guide-open]").forEach((link) => {
    link.setAttribute("role", "button");
    link.setAttribute("aria-haspopup", "dialog");
    link.addEventListener("click", open);
    link.addEventListener("keydown", (event) => {
      if (event.key === " ") {
        open(event);
      }
    });
  });
  find("[data-close]").addEventListener("click", close);
  find("[data-size-ask-shop]")?.addEventListener("click", () => guide.close());
  guide.addEventListener("click", (event) => {
    if (event.target === guide) {
      guide.close();
    }
  });

  const ask = find("[data-size-ask]");
  if (!ask) {
    return;
  }
  ask.hidden = false;
  const { dataset } = guide;
  const fields = Array.from(ask.querySelectorAll("[data-measure]"));
  const answer = find("[data-size-answer]");
  const take = find("[data-size-take]");
  const rows = Array.from(guide.querySelectorAll("[data-row]"), (row) => ({
    row,
    size: row.dataset.row,
    name: row.dataset.name,
    values: new Map(Array.from(row.querySelectorAll("[data-value]"), (cell) => cell.dataset.value.split(":").map(Number))),
  }));

  // Null when it is empty, NaN when it cannot be the measure of a person.
  const read = (typed) => {
    const text = Array.from(typed.trim(), (character) => {
      const code = character.charCodeAt(0);
      return (code >= 0x660 && code <= 0x669) || (code >= 0x6f0 && code <= 0x6f9) ? String(code & 15) : code === 0x66b || character === "/" ? "." : character;
    }).join("");
    const value = /^\d{2,3}(\.\d)?$/.test(text) ? Number(text) : NaN;
    return text === "" ? null : value >= 20 && value <= 250 ? value : NaN;
  };

  let chosen;
  const show = () => {
    const typed = fields.map((field) => [Number(field.dataset.measure), read(field.value)]).filter(([, value]) => value !== null);
    const isReadable = typed.every(([, value]) => !Number.isNaN(value));

    // The smallest one that no measure is too large for. One without a number for a measure says nothing about it. By the
    // numbers and not by the place in the chart, which the shop may have filled in as it liked.
    const smallest = (wanted) => rows
      .filter((row) => wanted.every(([measure, value]) => row.values.get(measure) >= value))
      .map((row) => ({ row, sum: wanted.reduce((sum, [measure]) => sum + row.values.get(measure), 0) }))
      .reduce((best, one) => (best && best.sum <= one.sum ? best : one), undefined)?.row;
    const found = isReadable && typed.length > 0 ? smallest(typed) : undefined;
    const isBetween = found && typed.length > 1 && new Set(typed.map((one) => smallest([one]))).size > 1;
    rows.forEach((row) => row.row.classList.toggle("size-table__found", row === found));
    const radio = found && radios.find((r) => r.dataset.size === found.size);
    const isOffered = radio && !radio.disabled;
    const canSew = radios.some((r) => r.dataset.size === "*" && !r.disabled);
    answer.hidden = typed.length === 0;
    answer.textContent = typed.length === 0 ? ""
      : !isReadable ? dataset.unreadable
      : [
          found ? fill(dataset.found, found.name) : dataset.none,
          isBetween ? dataset.between : "",
          !found || isOffered ? "" : fill(radio ? dataset.gone : dataset.notHere, found.name),
          !isOffered && canSew ? dataset.sewn : "",
        ].filter(Boolean).join(" ");
    chosen = isOffered ? radio : undefined;
    take.hidden = !chosen;
    take.textContent = chosen ? fill(dataset.take, found.name) : "";
  };
  fields.forEach((field) => field.addEventListener("input", show));
  take.addEventListener("click", () => {
    guide.close();
    chosen.checked = true;
    chosen.dispatchEvent(new Event("change", { bubbles: true }));
    chosen.focus();
  });
  show();
})();
