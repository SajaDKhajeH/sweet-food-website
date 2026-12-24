// Adds the price of the chosen shipping method to the total. The server decides what the order costs.
(() => {
  const form = document.querySelector("[data-checkout]");
  if (!form) {
    return;
  }

  const button = form.querySelector("[data-pay]");
  const buttonText = button.textContent;
  const numbers = new Intl.NumberFormat("fa-IR", { maximumFractionDigits: 0 });

  const show = () => {
    const chosen = form.querySelector("input[data-price]:checked");
    const sum = Number(form.dataset.subtotal) + Number(chosen?.dataset.price ?? 0);
    const amount = numbers.format(sum);
    const now = numbers.format(sum - Number(form.dataset.rest)); // The rest is paid when it is sewn.
    form.querySelectorAll("[data-total]").forEach((total) => {
      total.querySelector("strong").textContent = total.dataset.total.replace("{0}", amount);
      total.querySelector("span").textContent = chosen ? chosen.dataset.plus : total.dataset.plus;
    });
    form.querySelectorAll("[data-now]").forEach((part) => {
      part.querySelector("strong").textContent = part.dataset.now.replace("{0}", now);
    });
    button.textContent = chosen ? button.dataset.pay.replace("{0}", now) : buttonText;
  };

  form.addEventListener("change", show);
  show();
})();
