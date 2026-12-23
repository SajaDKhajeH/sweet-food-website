// The pictures of a product: the small ones move the large one without moving the page, and a click on it opens it in
// place, first whole and then in its real size. Without the script the links do both in the way of the browser.
(() => {
  for (const gallery of document.querySelectorAll("[data-gallery]")) {
    const list = gallery.querySelector("[data-pictures]");
    const pictures = Array.from(list.children);
    const thumbs = Array.from(gallery.querySelectorAll("[data-thumb]"));
    const calm = matchMedia("(prefers-reduced-motion: reduce)");

    thumbs.forEach((thumb, i) => {
      thumb.addEventListener("click", (event) => {
        event.preventDefault();
        const distance = pictures[i].getBoundingClientRect().left + pictures[i].offsetWidth / 2
          - list.getBoundingClientRect().left - list.offsetWidth / 2;
        list.scrollBy({ left: distance, behavior: calm.matches ? "auto" : "smooth" });
      });
    });

    if (thumbs.length > 0) {
      const seen = new IntersectionObserver((entries) => {
        for (const { target, isIntersecting } of entries) {
          if (isIntersecting) {
            thumbs.forEach((thumb, i) => thumb.setAttribute("aria-current", String(pictures[i] === target)));
          }
        }
      }, { root: list, threshold: 0.6 });
      pictures.forEach((picture) => seen.observe(picture));
    }

    const dialog = document.createElement("dialog");
    dialog.className = "zoom";
    dialog.setAttribute("aria-label", gallery.dataset.title);
    const close = document.createElement("button");
    close.type = "button";
    close.className = "button zoom__close";
    close.textContent = gallery.dataset.close;
    const image = document.createElement("img");
    dialog.append(close, image);
    gallery.append(dialog);

    close.addEventListener("click", () => dialog.close());
    dialog.addEventListener("click", (event) => {
      if (event.target === dialog) {
        dialog.close();
      }
    });

    // Stays at the point that was touched.
    image.addEventListener("click", (event) => {
      // Of the picture, which is smaller than its element until it has its real size.
      const scale = Math.min(image.offsetWidth / image.naturalWidth, image.offsetHeight / image.naturalHeight);
      const [x, y] = [
        0.5 + (event.offsetX - image.offsetWidth / 2) / (image.naturalWidth * scale),
        0.5 + (event.offsetY - image.offsetHeight / 2) / (image.naturalHeight * scale),
      ];
      if (dialog.classList.toggle("zoom--real")) {
        dialog.scrollTo({ top: y * dialog.scrollHeight - dialog.clientHeight / 2 });
        const box = image.getBoundingClientRect();
        dialog.scrollBy({ left: box.left + x * box.width - dialog.clientWidth / 2 });
      }
    });

    list.addEventListener("click", (event) => {
      const link = event.target.closest("[data-zoom]");
      if (link === null || event.ctrlKey || event.metaKey || event.shiftKey || !dialog.showModal) {
        return;
      }
      event.preventDefault();
      dialog.classList.remove("zoom--real");
      image.src = link.href;
      image.alt = link.querySelector("img").alt;
      dialog.showModal();
    });
  }
})();
