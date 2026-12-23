// Shows that a press was heard: the button of a form that is sent, or the link that was followed, gets a ring and cannot
// be pressed again until the next page is there. A form with data-wait covers the whole page with that text. The same file
// in both apps; without it everything works, only without a sign.
(() => {
  // Longer than a slow answer takes. After that something went wrong, and the visitor may try again.
  const patience = 30000;
  const { text } = document.currentScript.dataset;
  const held = new Set();
  let isSending = false;
  let timer;

  const box = document.createElement("div");
  box.className = "waiting";
  box.setAttribute("role", "status");
  box.innerHTML = '<div class="waiting__card"><span class="waiting__ring"></span><p></p></div>';
  document.body.append(box);

  const hold = (button) => {
    held.add(button);
    button.dataset.busy = "true";
    button.setAttribute("aria-busy", "true");
    if ("disabled" in button) {
      button.disabled = true;
    }
  };

  const free = (button) => {
    held.delete(button);
    delete button.dataset.busy;
    button.removeAttribute("aria-busy");
    if ("disabled" in button) {
      button.disabled = false;
    }
  };

  const release = () => {
    clearTimeout(timer);
    isSending = false;
    held.forEach(free);
    delete document.body.dataset.going;
    box.classList.remove("waiting--cover");
    box.querySelector("p").textContent = "";
  };

  const go = (button, cover) => {
    if (button) {
      hold(button);
    }
    document.body.dataset.going = "true";
    box.querySelector("p").textContent = cover ?? text;
    box.classList.toggle("waiting--cover", cover !== undefined);
    clearTimeout(timer);
    timer = setTimeout(release, patience);
  };

  // Enter in a field may press a button that nobody sees.
  const seen = (form, submitter) =>
    submitter && submitter.getAttribute("aria-hidden") !== "true"
      ? submitter
      : form.querySelector(".button--main") ?? form.querySelector("button:not([type=button], [aria-hidden=true])");

  document.addEventListener("submit", (event) => {
    if (isSending) {
      event.preventDefault();
      event.stopImmediatePropagation();
    }
  }, true);

  // Both wait until everybody else had a say. By then the form has also read its button, and a disabled one says nothing.
  document.addEventListener("submit", (event) => {
    const { target: form, submitter } = event;
    setTimeout(() => {
      if (!event.defaultPrevented) {
        isSending = true;

        // A button with an address of its own does something smaller than its form.
        go(seen(form, submitter), submitter?.hasAttribute("formaction") ? undefined : form.dataset.wait);
      }
    });
  });

  document.addEventListener("click", (event) => {
    const link = event.target.closest?.("a[href]");
    if (!link || event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey
      || (link.target && link.target !== "_self") || link.hasAttribute("download") || link.origin !== location.origin) {
      return;
    }

    const isHere = link.hash && link.pathname === location.pathname && link.search === location.search;
    setTimeout(() => {
      if (!event.defaultPrevented && !isHere) {
        go(link.matches(".button") ? link : null);
      }
    });
  });

  // Before the browser keeps the page for the way back: there nothing is waited for any more.
  addEventListener("pagehide", release);

  window.waiting = { go, hold, free };
})();
