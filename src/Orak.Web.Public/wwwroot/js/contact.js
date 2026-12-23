// The contact button: opens the ways to reach the business, and on a phone makes room while the visitor reads on.
(() => {
  const root = document.querySelector("[data-contact]");
  if (!root) {
    return;
  }

  const button = root.querySelector("button");
  const isOpen = () => root.classList.contains("contact--open");
  const open = (value) => {
    if (button) {
      root.classList.toggle("contact--open", value);
      button.setAttribute("aria-expanded", String(value));
    }
  };

  if (button) {
    root.hidden = false;
    button.addEventListener("click", () => open(!isOpen()));
    root.querySelector("ul").addEventListener("click", (event) => {
      if (event.target.closest("a")) {
        open(false);
      }
    });
    document.addEventListener("click", (event) => {
      if (!root.contains(event.target)) {
        open(false);
      }
    });
    document.addEventListener("keydown", (event) => {
      if (event.key === "Escape" && isOpen()) {
        open(false);
        button.focus();
      }
    });
    root.addEventListener("focusout", (event) => {
      if (event.relatedTarget && !root.contains(event.relatedTarget)) {
        open(false);
      }
    });
  }

  // Down hides it, up brings it back. A finger that trembles does neither.
  const enough = 12;
  const phone = matchMedia("(max-width: 47.99rem), (pointer: coarse) and (max-height: 30rem)");
  const show = (value) => {
    root.classList.toggle("contact--away", !value);
    if (!value) {
      open(false);
    }
  };

  // An iPhone scrolls beyond both ends and springs back.
  const position = () => Math.max(0, Math.min(scrollY, document.documentElement.scrollHeight - innerHeight));
  let last = position();
  let turn = last;
  addEventListener("scroll", () => {
    if (!phone.matches) {
      return;
    }

    const now = position();
    if ((now - last) * (last - turn) < 0) {
      turn = last;
    }

    last = now;
    if (now === 0 || turn - now > enough) {
      show(true);
    } else if (now - turn > enough) {
      show(false);
    }
  }, { passive: true });
  phone.addEventListener("change", () => show(true));
})();
