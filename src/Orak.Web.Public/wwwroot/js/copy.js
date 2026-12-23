// Copies the address of an order, which is the only way back to it. Browsers allow that over HTTPS only.
(() => {
  const copy = document.querySelector("[data-copy]");
  if (!copy || !navigator.clipboard) {
    return;
  }

  const answer = copy.querySelector("[data-copied]");
  copy.hidden = false;
  copy.querySelector("button").addEventListener("click", async () => {
    // Without the notice in the query, which is not true for long.
    await navigator.clipboard.writeText(location.origin + location.pathname);
    answer.textContent = answer.dataset.copied;
  });
})();
