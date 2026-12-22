// Shows the price of the typed quantity. The page works without it; the server decides what a quantity costs.
(() => {
  const form = document.querySelector("[data-buy]");
  if (!form) {
    return;
  }

  const input = form.querySelector("input[name=quantity]");
  const total = form.querySelector("[data-total]");
  const price = Number(form.dataset.price);
  const numbers = new Intl.NumberFormat("fa-IR", { maximumFractionDigits: 0 });

  // Persian and Arabic digits, and the decimal point and group separator of Persian.
  const toAscii = (character) => {
    const code = character.charCodeAt(0);
    if ((code >= 0x660 && code <= 0x669) || (code >= 0x6f0 && code <= 0x6f9)) {
      return String(code & 15);
    }
    return code === 0x66b ? "." : code === 0x66c ? "" : character;
  };

  const show = () => {
    const text = Array.from(input.value.trim(), toAscii).join("");
    const quantity = /^\d{1,7}(\.\d{1,2})?$/.test(text) ? Number(text) : 0;
    total.hidden = quantity === 0;
    // In hundredths, because a fraction such as 1.15 is not exact.
    const amount = Math.round((price * Math.round(quantity * 100)) / 100);
    total.querySelector("strong").textContent = total.dataset.total.replace("{0}", numbers.format(amount));
  };

  input.addEventListener("input", show);
  show();
})();
