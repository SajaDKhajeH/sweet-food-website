// Copies the text of a button, or else the address of the page. Browsers allow that over HTTPS only.
(() => {
  if (!navigator.clipboard) {
    return;
  }

  for (const copy of document.querySelectorAll("[data-copy]")) {
    const answer = copy.querySelector("[data-copied]");
    copy.hidden = false;
    copy.querySelector("button").addEventListener("click", async () => {
      // Without the notice in the query, which is not true for long.
      await navigator.clipboard.writeText(copy.dataset.copy || location.origin + location.pathname);
      answer.textContent = answer.dataset.copied;
    });
  }
})();
