// What the panel needs from the browser. The components call window.orak; the rest works by attributes.
const focusable = "input:not([type=hidden], [type=file], [tabindex='-1']), textarea, select, button, [contenteditable=true], [tabindex='0']";

const motion = () => (matchMedia("(prefers-reduced-motion: reduce)").matches ? "auto" : "smooth");

function goTo(target) {
  target.querySelector(":scope > details")?.setAttribute("open", "");
  target.scrollIntoView({ block: "start", behavior: motion() });
  if (!target.hasAttribute("tabindex")) {
    target.tabIndex = -1;
  }

  target.focus({ preventScroll: true });
}

function reveal(element) {
  for (let node = element.closest("details"); node; node = node.parentElement?.closest("details")) {
    node.open = true;
  }

  element.scrollIntoView({ block: "center", behavior: motion() });
}

window.orak = {
  // Shows the part of the page the address names; the browser looked for it before it was there.
  showHash() {
    const target = location.hash.length > 1 && document.getElementById(decodeURIComponent(location.hash.slice(1)));
    if (target) {
      goTo(target);
    }
  },

  // Takes the user to a field that has to be corrected; without a name, to the list of errors above the form.
  focusField(name) {
    const found = name && document.querySelector(`[data-field="${CSS.escape(name)}"]`);
    if (!found) {
      const summary = document.querySelector("[data-form-errors]");
      if (summary) {
        reveal(summary);
        summary.focus({ preventScroll: true });
      }

      return;
    }

    // A choice is a hidden input inside the box that takes the keyboard.
    const box = found.closest(".mud-select") ?? found;
    reveal(box);
    const target = box.matches(focusable) ? box : box.querySelector(focusable);
    target?.focus({ preventScroll: true });
  },
};

document.addEventListener("click", (event) => {
  const link = event.target.closest?.("[data-goto]");
  const target = link && document.getElementById(link.dataset.goto);
  if (!target) {
    return;
  }

  event.preventDefault();
  goTo(target);
});

// The account pages have no circuit, so the button that shows a password works here.
document.addEventListener("click", (event) => {
  const button = event.target.closest?.("[data-show-password]");
  if (!button) {
    return;
  }

  const input = document.getElementById(button.dataset.showPassword);
  const isShown = input.type === "text";
  input.type = isShown ? "password" : "text";
  button.setAttribute("aria-pressed", String(!isShown));
});

// A press goes to the server and back before its button can change. Until that answer the browser shows that it was heard;
// after it, whatever still takes time is shown by the components themselves. The server answers in order, so its answer to
// "heard?" comes after what the press has changed.
const heard = async () => {
  try {
    await DotNet.invokeMethodAsync("Orak.Web.Cms", "Heard");
  } catch {
    // Without a circuit nothing was sent.
  }
};

document.addEventListener("click", (event) => {
  const button = event.target.closest?.("button.mud-button-root");
  if (!button || button.disabled) {
    return;
  }

  button.dataset.pressed = "true";
  setTimeout(async () => {
    await heard();
    delete button.dataset.pressed;
  });
}, true);

// The same for a link inside the panel. The first answer is about leaving the page, the second about the next one.
document.addEventListener("click", (event) => {
  const link = event.target.closest?.("a[href]");
  setTimeout(async () => {
    if (link && event.defaultPrevented && link.origin === location.origin && !link.hasAttribute("download")) {
      document.body.dataset.going = "true";
      await heard();
      await heard();
      delete document.body.dataset.going;
    }
  });
});

// An Excel file takes the server a while, and a browser does not say when a download begins. So the page fetches it.
document.addEventListener("click", async (event) => {
  const link = event.target.closest?.("a[download]");
  if (!link || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) {
    return;
  }

  event.preventDefault();
  if (link.dataset.busy) {
    return;
  }

  waiting.hold(link);
  try {
    const answer = await fetch(link.href);
    const name = /filename="?([^";]+)/.exec(answer.headers.get("Content-Disposition"))?.[1];
    if (!answer.ok || !name) {
      location.assign(link.href); // Signed out, or refused: that page says why.
      return;
    }

    const file = document.createElement("a");
    file.href = URL.createObjectURL(await answer.blob());
    file.download = name;
    file.click();
    setTimeout(() => URL.revokeObjectURL(file.href), 60000);
  } catch {
    location.assign(link.href);
  } finally {
    waiting.free(link);
  }
});
