// The quantities on the page of a product and in the cart: the buttons beside them, the tape measure (tape.js), what they
// cost and what is wrong with them. Everything else works without it; the server checks the same rules again and decides
// what a quantity costs.
(() => {
  const numbers = new Intl.NumberFormat("fa-IR", { maximumFractionDigits: 2 });
  const fill = (template, ...values) => values.reduce((text, value, i) => text.replace(`{${i}}`, value), template);

  // Persian and Arabic digits, and the decimal point and group separator of Persian.
  const toAscii = (character) => {
    const code = character.charCodeAt(0);
    if ((code >= 0x660 && code <= 0x669) || (code >= 0x6f0 && code <= 0x6f9)) {
      return String(code & 15);
    }
    return code === 0x66b ? "." : code === 0x66c ? "," : character;
  };

  // All quantities are in hundredths, because a fraction such as 1.15 is not exact. Null when it cannot be read.
  // People also write 2/5 for two and a half, and the unit behind the number.
  const read = (typed, unit) => {
    const number = typed.trim();
    const text = Array.from(number.endsWith(unit) ? number.slice(0, -unit.length).trim() : number, toAscii).join("").replace("/", ".");
    if (!/^(\d{1,3}(,\d{3})+|\d{1,7})(\.\d{1,2}0*)?$/.test(text)) {
      return null;
    }
    return Math.round(Number(text.replaceAll(",", "")) * 100);
  };
  const write = (quantity) => numbers.format(quantity / 100);

  // For one unit. More of it may be cheaper: the steps are written "5:380000;10:360000".
  const priceAt = ({ price, tiers }, quantity) =>
    (tiers ? tiers.split(";") : []).map((step) => step.split(":").map(Number))
      .reduce((toman, [from, less]) => (quantity >= from * 100 ? less : toman), Number(price));
  globalThis.priceAt = priceAt; // For the guide of lengths.

  // A value that lives as long as the tab. Null when there is none, and when the browser keeps nothing.
  const kept = (key, value) => {
    try {
      const before = sessionStorage.getItem(key);
      if (value === undefined) {
        sessionStorage.removeItem(key);
      } else {
        sessionStorage.setItem(key, value);
      }
      return before;
    } catch {
      return null;
    }
  };

  const fields = Array.from(document.querySelectorAll("[data-quantity]"), (element) => {
    const { dataset } = element;
    const [min, step] = [dataset.min, dataset.step].map((n) => Math.round(Number(n) * 100));
    let available = Math.round(Number(dataset.available) * 100);
    const input = element.querySelector("input");
    const error = element.querySelector(".field__error");
    const rule = element.querySelector(".field__hint");
    const ruleText = rule.textContent;
    const words = element.querySelector("[data-words]");
    const quick = Array.from(element.querySelectorAll("[data-quick]"));
    const buttons = Array.from(element.querySelectorAll("[data-change]"));
    const totals = Array.from(input.closest("[data-line]").querySelectorAll("[data-total]"));
    let pause;
    let tape;
    let isTyped = false; // What is in the field came from the keyboard, and not from the tape.
    let isTouched = false;
    const pen = words && document.createElement("canvas").getContext("2d");
    const quantityOf = () => read(input.value, dataset.unit);

    // The nearest that can be bought, or undefined.
    const smaller = (quantity) =>
      quantity < min ? undefined
        : quantity > available ? available
        : min + Math.floor((quantity - min) / step) * step;
    const larger = (quantity) =>
      [quantity <= min ? min : min + Math.ceil((quantity - min) / step) * step].find((q) => q <= available);

    const problem = () => {
      const quantity = quantityOf();
      if (quantity === null) {
        return dataset.unreadable;
      }
      if (quantity === 0 && dataset.canBeZero === "true") {
        return "";
      }
      if (available > 0 && (quantity < min || (quantity - min) % step !== 0)) {
        const nearest = [smaller(quantity), larger(quantity)].filter((q) => q !== undefined).map(write);
        return fill(dataset.offStep, write(quantity), nearest.length === 2 ? fill(dataset.either, ...nearest) : nearest[0]);
      }
      return quantity > available ? dataset.notEnough : "";
    };

    const costs = (toman) => (problem() ? 0 : Math.round((toman * quantityOf()) / 100));
    const amount = () => costs(priceAt(dataset, quantityOf()));

    const showProblem = () => {
      const text = problem();
      error.textContent = text;
      error.hidden = !text;
      if (words) {
        words.hidden = Boolean(text);
      }
      if (text) {
        input.setAttribute("aria-invalid", "true");
      } else {
        input.removeAttribute("aria-invalid");
      }
      return !text;
    };

    // While the tape still moves, from where it goes.
    const next = (direction) => {
      const quantity = tape && !isTyped ? Math.round(tape.target * 100) : quantityOf();
      return quantity === null ? min : direction > 0 ? larger(quantity + 1) : quantity > min ? smaller(quantity - 1) : undefined;
    };

    // 2.5 is easily mistaken for 25 or 2.05, so a length with a fraction is also said in metres and centimetres.
    const say = (quantity) => {
      const [metres, centimetres] = [Math.floor(quantity / 100), quantity % 100].map((n) => numbers.format(n));
      return quantity % 100 === 0 ? "" : quantity < 100 ? fill(dataset.centimetres, centimetres) : fill(dataset.both, metres, centimetres);
    };

    // The price of which length it is now, and what is missing for the next one.
    const tiers = element.closest("form").querySelector(".tiers");
    const showTiers = () => {
      if (!tiers) {
        return;
      }
      const quantity = problem() ? 0 : quantityOf();
      const items = Array.from(tiers.querySelectorAll("li"));
      const isReached = (item) => quantity >= Number(item.dataset.from) * 100;
      const now = items.findLast(isReached) ?? items[0];
      items.forEach((item) => (item === now ? item.setAttribute("aria-current", "true") : item.removeAttribute("aria-current")));
      const following = items.find((item) => !isReached(item));
      const from = following ? Number(following.dataset.from) * 100 : 0;
      const hint = tiers.querySelector("[data-tier-hint]");
      hint.hidden = !following || quantity === 0 || from > available;
      if (!hint.hidden) {
        hint.textContent = fill(hint.dataset.tierHint, write(from - quantity), numbers.format(priceAt(dataset, from)));
      }
    };

    const show = () => {
      const quantity = quantityOf();
      const isAll = quantity === available && available > 0;
      const about = isAll ? dataset.all : ruleText;
      if (rule.textContent !== about) {
        rule.textContent = about; // Read out only when it says something else.
      }
      rule.classList.toggle("field__hint--all", isAll);
      quick.forEach((button) => button.setAttribute("aria-pressed", String(Number(button.value) * 100 === quantity)));
      if (words) {
        words.textContent = isTouched ? (problem() ? "" : say(quantity)) : dataset.hint;

        // As wide as what is in it, so that the number and its unit stand in the middle together.
        pen.font = getComputedStyle(input).font;
        input.style.width = `${Math.max(24, Math.ceil(pen.measureText(input.value).width) + 6)}px`;
      }
      totals.forEach((total) => {
        total.hidden = amount() === 0;
        total.querySelector("strong").textContent = fill(total.dataset.total, numbers.format(amount()));
        const before = total.querySelector("del");
        if (before) {
          const list = costs(Number(dataset.listPrice));
          before.hidden = list <= amount();
          before.textContent = numbers.format(list);
        }
      });
      showTiers();

      // Not disabled, because a disabled button loses the focus of the keyboard.
      buttons.forEach((button) => button.setAttribute("aria-disabled", next(Number(button.dataset.change)) === undefined));
    };

    const changed = () => {
      show();
      clearTimeout(pause);
      if (problem()) {
        // Whoever is still typing gets time to finish.
        pause = setTimeout(showProblem, 800);
      } else {
        showProblem();
      }
      dataset.isReady = String(!problem() && quantityOf() > 0);
      element.dispatchEvent(new CustomEvent("quantity", { bubbles: true })); // For the cart.
    };

    const set = (quantity) => {
      input.value = write(quantity);
      changed();
    };

    // From here on the number is again the one of the tape.
    const take = () => {
      if (isTyped) {
        isTyped = false;
        set(Math.round(tape.value * 100));
      }
    };

    // Moves there. The number follows the tape on its way.
    const go = (quantity, stiffness) => {
      isTouched = true;
      if (!tape) {
        set(quantity);
        return;
      }
      take();
      tape.go(quantity / 100, stiffness);
    };

    // Whoever goes on now means where the tape was going, not where it is.
    const settle = () => {
      if (tape && !isTyped) {
        set(Math.round(tape.target * 100));
      }
    };

    const follow = () => {
      if (tape && !tape.isHeld && isTyped && !problem()) {
        tape.go(quantityOf() / 100, 9);
      }
    };

    let following;
    input.addEventListener("input", () => {
      isTyped = isTouched = true;
      changed();
      clearTimeout(following);
      following = setTimeout(follow, 600);
    });
    input.addEventListener("change", () => {
      follow();
      if (!problem()) {
        input.value = write(quantityOf());
        show();
      }

      // Not at once: a message that moves the button under the mouse would lose the click that ended the typing.
      clearTimeout(pause);
      pause = setTimeout(showProblem, 300);
    });
    input.addEventListener("keydown", (event) => {
      const direction = { ArrowUp: 1, ArrowDown: -1, PageUp: 1, PageDown: -1 }[event.key];
      if (direction === undefined || available === 0) {
        return;
      }
      event.preventDefault();
      const from = next(direction);
      const metre = from !== undefined && event.key.startsWith("Page")
        ? Math.min(available, Math.max(min, from + direction * Math.max(0, 100 - step)))
        : from;
      if (metre !== undefined) {
        go(direction > 0 ? smaller(metre) : larger(metre), 14);
      }
    });

    buttons.forEach((button) => {
      const direction = Number(button.dataset.change);
      const change = () => {
        const quantity = next(direction);
        if (quantity !== undefined) {
          go(quantity, 14);
        }
      };

      // Held down, it goes on; the click at the end of that is not another one.
      let wait;
      let isRepeating = false;
      const stop = () => clearInterval(wait);
      button.hidden = available === 0;
      button.addEventListener("pointerdown", () => {
        isRepeating = false;
        stop();
        wait = setTimeout(() => {
          isRepeating = true;
          wait = setInterval(change, 110);
        }, 420);
      });
      ["pointerup", "pointerleave", "pointercancel"].forEach((end) => button.addEventListener(end, stop));
      button.addEventListener("click", () => {
        if (!isRepeating) {
          change();
        }
        isRepeating = false;
      });
    });
    quick.forEach((button) => button.addEventListener("click", () => go(Math.round(Number(button.value) * 100))));

    // From the guide of lengths.
    element.addEventListener("length", (event) => go(Math.round(event.detail * 100), 5));

    // There is not as much of each size, and what is sewn to measure may cost more.
    const { price, tiers: steps, listPrice } = dataset;
    element.closest("form").querySelectorAll("[data-size]").forEach((size) => {
      const choose = () => {
        if (size.checked) {
          available = Math.round(Number(size.dataset.available) * 100);
          dataset.notEnough = size.dataset.notEnough;
          dataset.all = size.dataset.all;
          const own = size.dataset.price ? size.dataset : { price, tiers: steps, listPrice };
          dataset.price = own.price;
          dataset.tiers = own.tiers;
          dataset.listPrice = own.listPrice;
          if (tiers) {
            tiers.hidden = own === size.dataset; // These are the prices of the others.
          }
          changed();
        }
      };
      size.addEventListener("change", choose);
      choose(); // The browser may have kept a choice from before.
    });

    const canvas = element.querySelector("canvas");
    if (canvas && globalThis.createTape && available > 0) {
      let buzzed = 0;
      const typed = quantityOf();
      isTyped = Boolean(problem());
      tape = globalThis.createTape(canvas, {
        min: min / 100,
        step: step / 100,
        max: available / 100,
        value: (problem() ? larger(typed ?? min) ?? smaller(typed) : typed) / 100,
        color: canvas.dataset.color,
        onValue: (metres) => {
          if (!isTyped) {
            set(Math.round(metres * 100));
          }
        },
        onGrab: () => {
          isTouched = true;
          input.blur();
          take();
          show();
        },
        onStep: () => {
          const now = performance.now();
          if (now - buzzed > 45) {
            buzzed = now;
            navigator.vibrate?.(5);
          }
        },
      });
      input.addEventListener("focus", () => input.select());

      // Once in each visit it moves a little by itself, which shows that it can be pulled.
      const seen = new IntersectionObserver(([shown]) => {
        if (shown.isIntersecting) {
          seen.disconnect();
          setTimeout(() => {
            if (!isTouched && kept("orak.tape", "seen") === null) {
              tape.hint();
            }
          }, 700);
        }
      }, { threshold: 0.9 });
      seen.observe(canvas);

      // While it is where the contact button floats, that one makes room.
      new IntersectionObserver(([shown]) => {
        element.classList.toggle("metres--low", shown.isIntersecting);
      }, { rootMargin: "-65% 0px 0px 0px" }).observe(element);

      // Its letters are wider or narrower than the ones that stood in for them.
      document.fonts?.ready.then(show);
    }
    show();
    dataset.isReady = String(!problem() && quantityOf() > 0);
    return { input, showProblem, settle };
  });

  fields[0]?.input.form.addEventListener("submit", (event) => {
    fields.forEach((field) => field.settle());

    // A button with an address of its own is a colour, which may be chosen at any time.
    const wrong = event.submitter?.hasAttribute("formaction") ? [] : fields.filter((field) => !field.showProblem());
    if (wrong.length > 0) {
      event.preventDefault();
      wrong[0].input.focus();
    }
  });

  // Only a phone shows the bar.
  const bar = document.querySelector("[data-buy-bar]");
  if (bar) {
    new IntersectionObserver(([main]) => {
      bar.hidden = main.isIntersecting;
    }).observe(document.querySelector("[data-buy-button]"));
  }

  // Another colour is another page, which opens at the same place.
  const colors = document.querySelector("form [data-colors]");
  const place = "orak.colors";
  const before = kept(place);
  if (!colors) {
    return;
  }
  if (before !== null) {
    window.scrollBy({ top: colors.getBoundingClientRect().top - Number(before), behavior: "instant" });
    if (!document.querySelector("[aria-invalid]")) {
      colors.querySelector("[aria-current]")?.focus({ preventScroll: true });
    }
  }
  colors.addEventListener("click", (event) => {
    const button = event.target.closest("button");
    if (!button) {
      return;
    }
    event.preventDefault();
    kept(place, colors.getBoundingClientRect().top);
    fields[0]?.settle();

    // Without a quantity, unless one was typed: that page is ready on the server.
    const { form } = button;
    const quantity = form.elements.quantity.value;
    const address = new URL(button.formAction);
    address.hash = "";
    address.searchParams.set(button.name, button.value);
    const size = form.querySelector("[data-size]:checked");
    if (size) {
      address.searchParams.set(size.name, size.value);
    }
    if (quantity !== form.dataset.buy) {
      address.searchParams.set("quantity", quantity);
    }
    window.waiting?.go(button);
    location.assign(address);
  });
})();
