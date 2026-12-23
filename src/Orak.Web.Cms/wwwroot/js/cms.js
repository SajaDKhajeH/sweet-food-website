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
