// The last 24 hours of a discount on the page of a product: how long it still is instead of the date. The server decides
// what is on sale; a page that is open for longer than that says that it is over.
(() => {
  const day = 24 * 60;
  const numbers = new Intl.NumberFormat("fa-IR");
  document.querySelectorAll("[data-until]").forEach((element) => {
    const { dataset } = element;
    const show = () => {
      const minutes = Math.ceil((Number(dataset.until) - Date.now()) / 60000);
      if (minutes <= 0) {
        element.textContent = dataset.over;
        return;
      }
      if (minutes <= day) {
        element.textContent = (minutes < 60 ? dataset.minutes : dataset.hours.replace("{0}", numbers.format(Math.floor(minutes / 60))))
          .replace(minutes < 60 ? "{0}" : "{1}", numbers.format(minutes % 60));
      }
      setTimeout(show, 60000 - (Date.now() % 60000));
    };
    show();
  });
})();
