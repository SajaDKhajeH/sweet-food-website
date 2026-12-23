// The quantities on the page of a product and in the cart: the buttons beside them, what they cost and what is wrong with
// them. Everything else works without it; the server checks the same rules again and decides what a quantity costs.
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
  const read = (typed) => {
    const text = Array.from(typed.trim(), toAscii).join("");
    if (!/^(\d{1,3}(,\d{3})+|\d{1,7})(\.\d{1,2}0*)?$/.test(text)) {
      return null;
    }
    return Math.round(Number(text.replaceAll(",", "")) * 100);
  };
  const write = (quantity) => numbers.format(quantity / 100);

  const fields = Array.from(document.querySelectorAll("[data-quantity]"), (element) => {
    const { dataset } = element;
    const [min, step, available] = [dataset.min, dataset.step, dataset.available].map((n) => Math.round(Number(n) * 100));
    const input = element.querySelector("input");
    const error = element.querySelector(".field__error");
    const buttons = Array.from(element.querySelectorAll("[data-change]"));
    const totals = Array.from(input.closest("[data-line]").querySelectorAll("[data-total]"));
    let pause;

    // The nearest that can be bought, or undefined.
    const smaller = (quantity) =>
      quantity < min ? undefined
        : quantity > available ? available
        : min + Math.floor((quantity - min) / step) * step;
    const larger = (quantity) =>
      [quantity <= min ? min : min + Math.ceil((quantity - min) / step) * step].find((q) => q <= available);

    const problem = () => {
      const quantity = read(input.value);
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

    const amount = () => (problem() ? 0 : Math.round((Number(dataset.price) * read(input.value)) / 100));

    const showProblem = () => {
      const text = problem();
      error.textContent = text;
      error.hidden = !text;
      if (text) {
        input.setAttribute("aria-invalid", "true");
      } else {
        input.removeAttribute("aria-invalid");
      }
      return !text;
    };

    const next = (direction) => {
      const quantity = read(input.value);
      return quantity === null ? min : direction > 0 ? larger(quantity + 1) : quantity > min ? smaller(quantity - 1) : undefined;
    };

    const show = () => {
      totals.forEach((total) => {
        total.hidden = amount() === 0;
        total.querySelector("strong").textContent = fill(total.dataset.total, numbers.format(amount()));
      });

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
      showSubtotal();
    };

    input.addEventListener("input", changed);
    input.addEventListener("change", () => {
      // Not at once: a message that moves the button under the mouse would lose the click that ended the typing.
      clearTimeout(pause);
      pause = setTimeout(showProblem, 300);
    });
    buttons.forEach((button) => {
      button.hidden = available === 0;
      button.addEventListener("click", () => {
        const quantity = next(Number(button.dataset.change));
        if (quantity !== undefined) {
          input.value = write(quantity);
          changed();
        }
      });
    });
    show();
    return { input, amount, showProblem };
  });

  const subtotal = document.querySelector("[data-subtotal]");
  const free = document.querySelector("[data-free-from]");
  function showSubtotal() {
    if (subtotal) {
      const sum = fields.reduce((amount, field) => amount + field.amount(), 0);
      subtotal.querySelector("strong").textContent = fill(subtotal.dataset.subtotal, numbers.format(sum));
      if (free) {
        const missing = Number(free.dataset.freeFrom) - sum;
        free.textContent = missing > 0 ? fill(free.dataset.missing, numbers.format(missing)) : free.dataset.reached;
      }
    }
  }

  fields[0]?.input.form.addEventListener("submit", (event) => {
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
  const remember = (value) => {
    try {
      const before = sessionStorage.getItem(place);
      if (value === undefined) {
        sessionStorage.removeItem(place);
      } else {
        sessionStorage.setItem(place, value);
      }
      return before;
    } catch {
      return null; // The browser keeps nothing; the page opens at its colours then.
    }
  };
  const before = remember();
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
    remember(colors.getBoundingClientRect().top);

    // Without a quantity, unless one was typed: that page is ready on the server.
    const { form } = button;
    const quantity = form.elements.quantity.value;
    const address = new URL(button.formAction);
    address.hash = "";
    address.searchParams.set(button.name, button.value);
    if (quantity !== form.dataset.buy) {
      address.searchParams.set("quantity", quantity);
    }
    location.assign(address);
  });
})();
