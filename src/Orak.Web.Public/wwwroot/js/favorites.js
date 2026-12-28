// The hearts of the products and their number in the header. A page is the same for everybody, because it may come from a
// cache, so which hearts are full is asked for here, and only by a browser that has kept something. Without this file a
// heart still adds its product, and leads to the list.
(() => {
  const { dataset: texts } = document.currentScript;
  const numbers = new Intl.NumberFormat("fa-IR");
  const link = document.querySelector("[data-favorites-link]");
  const hearts = () => Array.from(document.querySelectorAll("[data-favorite]"));
  const changed = new Set(); // Pressed on this page: an answer that was on its way does not know of them.
  const saving = new Set();
  let last = Promise.resolve();
  let timer;

  // A number, or "new" when nobody has counted since the sign-in. Undefined when there is nothing to ask for.
  const kept = () => /(?:^|; )orak\.favorites-count=([^;]*)/.exec(document.cookie)?.[1];

  const showCount = (count) => {
    const badge = link.querySelector(".header-link__count");
    badge.hidden = !(count > 0);
    badge.textContent = numbers.format(count || 0);
    link.setAttribute("aria-label", count > 0
      ? link.dataset.favoritesLink.replace("{0}", numbers.format(count))
      : link.querySelector(".header-link__text").textContent);
  };

  const isOn = (heart) => heart.dataset.on === "true" || heart.getAttribute("aria-pressed") === "true";

  const paint = (heart, on) => {
    const { onText } = heart.dataset;
    if (onText === undefined) {
      heart.setAttribute("aria-pressed", String(on));
      return;
    }

    // One with a text says it with the text.
    const text = heart.querySelector("span");
    heart.dataset.offText ??= text.textContent;
    heart.dataset.on = String(on);
    text.textContent = on ? onText : heart.dataset.offText;
  };

  const paintAll = (product, on) => hearts().filter((heart) => heart.value === product).forEach((heart) => paint(heart, on));

  // Outside of the page until it is needed, but there from the start: only then is it read out.
  const note = document.createElement("div");
  note.className = "favorites-note";
  note.setAttribute("role", "status");
  document.body.append(note);

  const hide = () => note.replaceChildren();
  const hideLater = () => {
    clearTimeout(timer);
    timer = setTimeout(hide, 5000);
  };
  const say = (text, leadsOn) => {
    const line = document.createElement("p");
    line.textContent = text;
    note.replaceChildren(line);
    if (leadsOn && location.pathname !== texts.list) {
      const list = document.createElement("a");
      list.href = texts.list;
      list.textContent = texts.see;
      note.append(list);
    }
    hideLater();
  };
  for (const event of ["pointerenter", "focusin"]) {
    note.addEventListener(event, () => clearTimeout(timer));
  }
  for (const event of ["pointerleave", "focusout"]) {
    note.addEventListener(event, hideLater);
  }

  const ask = async () => {
    const count = kept();
    showCount(Number(count));
    if (count === undefined) {
      hearts().forEach((heart) => paint(heart, false)); // The page as it was, after somebody has signed out.
      return;
    }

    if (count !== "new" && hearts().length === 0) {
      return;
    }

    try {
      const answer = await fetch(texts.state, { headers: { Accept: "application/json" } });
      if (!answer.ok) {
        return;
      }

      const products = new Set((await answer.json()).products);
      hearts().filter((heart) => !changed.has(heart.value)).forEach((heart) => paint(heart, products.has(heart.value)));
      if (changed.size === 0) {
        showCount(products.size);
      }
    } catch (error) {
      console.warn("The favourites were not read.", error); // The hearts stay empty, and a press still adds.
    }
  };

  // One after the other: an answer replaces the whole list of a guest, so of two at once one would be forgotten. It
  // arrives even when the visitor has already followed a link.
  const save = (address, fields) => {
    last = last.catch(() => {}).then(() => fetch(address, {
      method: "POST",
      headers: { Accept: "application/json" },
      body: new URLSearchParams(fields),
      keepalive: true,
    }));
    return last;
  };

  document.addEventListener("submit", async (event) => {
    const { target: form, submitter: heart } = event;
    if (!form.matches("[data-favorites]") || !heart?.matches("[data-favorite]")) {
      return;
    }

    event.preventDefault();
    const product = heart.value;
    if (saving.has(product)) {
      return;
    }

    const on = !isOn(heart);
    saving.add(product);
    changed.add(product);
    paintAll(product, on);
    try {
      const answer = await save(on ? texts.add : texts.remove, { [heart.name]: product });
      const isJson = answer.headers.get("Content-Type")?.startsWith("application/json");
      const { count, problem } = isJson ? await answer.json() : {};
      if (answer.ok && isJson) {
        showCount(count);
        say(on ? texts.added : texts.removed, on);
      } else {
        paintAll(product, !on);
        say(problem ?? texts.failed);
      }
    } catch {
      paintAll(product, !on);
      say(texts.failed);
    } finally {
      saving.delete(product);
    }
  });

  // The page as it was, when the visitor comes back to it: something may have changed on another one.
  addEventListener("pageshow", (event) => {
    if (event.persisted) {
      changed.clear();
      hide();
      ask();
    }
  });

  ask();
})();
