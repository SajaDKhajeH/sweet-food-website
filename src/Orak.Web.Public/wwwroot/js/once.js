// A form is sent once, however often its button is pressed while the page waits.
(() => {
  for (const form of document.querySelectorAll("form[data-once]")) {
    form.addEventListener("submit", (event) => {
      if (form.dataset.sent) {
        event.preventDefault();
        return;
      }

      form.dataset.sent = "true";
      form.querySelector("button:not([type])").dataset.busy = "true";
    });
  }

  // The page as it was, when the visitor comes back to it.
  addEventListener("pageshow", () => {
    for (const form of document.querySelectorAll("form[data-sent]")) {
      delete form.dataset.sent;
      delete form.querySelector("button:not([type])").dataset.busy;
    }
  });
})();
