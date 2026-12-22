// Adds the price of the chosen shipping method to the total. The server decides what the order costs.
(() => {
  const form = document.querySelector("[data-checkout]");
  if (!form) {
    return;
  }

  const total = form.querySelector("[data-total]");
  const numbers = new Intl.NumberFormat("fa-IR", { maximumFractionDigits: 0 });

  const show = () => {
    const chosen = form.querySelector("input[type=radio]:checked");
    total.hidden = !chosen;
    if (chosen) {
      const amount = Number(form.dataset.subtotal) + Number(chosen.dataset.price);
      total.querySelector("strong").textContent = total.dataset.total.replace("{0}", numbers.format(amount));
    }
  };

  form.addEventListener("change", show);
  show();
})();
