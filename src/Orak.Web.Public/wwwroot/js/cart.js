// A quantity that changes in the cart is saved, and the sums come back from the server: only it knows the rules of the
// discounts. Without this file the button below the lines does the same.
(() => {
  const form = document.querySelector("[data-cart]");
  const summary = document.getElementById("summary");
  const status = document.querySelector("[data-cart-status]");
  let wait;
  let request;

  const stop = () => {
    clearTimeout(wait);
    request?.abort();
  };

  const refresh = async () => {
    // What cannot be bought is not saved, and neither is a zero, which takes the line away: that is for the button.
    const quantities = Array.from(form.querySelectorAll("[data-quantity]"));
    if (quantities.some((field) => field.dataset.isReady !== "true")) {
      return;
    }

    summary.setAttribute("aria-busy", "true");
    request = new AbortController();
    const sent = new FormData(form);
    sent.delete("code"); // Not finished yet; only its button sends it.
    try {
      const answer = await fetch(form.action, { method: "POST", body: new URLSearchParams(sent), signal: request.signal });
      const page = new DOMParser().parseFromString(await answer.text(), "text/html");
      const fresh = page.getElementById("summary");
      if (!answer.ok || !fresh || page.querySelector("[aria-invalid]")
        || page.querySelectorAll("[data-quantity]").length !== quantities.length) {
        location.assign(answer.url); // Something else has changed, which the whole page explains.
        return;
      }

      const typed = document.getElementById("code-field");
      const isTyping = typed !== null && document.activeElement === typed;
      page.querySelectorAll("[data-fresh]").forEach((part) => {
        document.getElementById(part.id)?.replaceChildren(...part.childNodes);
      });
      const code = document.getElementById("code-field");
      if (typed && code) {
        code.value = typed.value;
        if (isTyping) {
          code.focus();
        }
      }
      summary.classList.remove("cart__summary--old");
      status.textContent = summary.querySelector(".sums__total")?.textContent ?? "";
    } catch (error) {
      if (error.name !== "AbortError") {
        console.warn("The cart was not saved.", error); // The numbers stay pale, and the buttons still work.
      }
    } finally {
      summary.removeAttribute("aria-busy");
    }
  };

  form.addEventListener("quantity", () => {
    summary.classList.add("cart__summary--old");
    stop();
    wait = setTimeout(refresh, 600);
  });
  document.addEventListener("submit", stop);
})();
