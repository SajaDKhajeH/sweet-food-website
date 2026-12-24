// The pictures of a work: a click opens one large, the arrows, a swipe and the keys lead to the next. Without the script the
// links show the large picture in the way of the browser.
(() => {
  const wall = document.querySelector("[data-lightbox]");
  if (!wall || !HTMLDialogElement.prototype.showModal) {
    return;
  }

  const links = Array.from(wall.querySelectorAll("a"));
  const dialog = document.createElement("dialog");
  dialog.className = "lightbox";
  dialog.setAttribute("aria-label", wall.dataset.title);
  const picture = document.createElement("img");
  const place = document.createElement("p");
  place.setAttribute("aria-live", "polite");
  const button = (name, label) => {
    const made = document.createElement("button");
    made.type = "button";
    made.className = `lightbox__button lightbox__${name}`;
    made.setAttribute("aria-label", label);
    dialog.append(made);
    return made;
  };
  dialog.append(picture, place);
  const close = button("close", wall.dataset.close);
  const previous = button("previous", wall.dataset.previous);
  const next = button("next", wall.dataset.next);
  document.body.append(dialog);

  const number = new Intl.NumberFormat("fa-IR");
  let current = 0;
  const show = (index) => {
    current = (index + links.length) % links.length;
    picture.src = links[current].href;
    picture.alt = links[current].querySelector("img").alt;
    place.textContent = `${number.format(current + 1)} / ${number.format(links.length)}`;

    // The one after it is there when it is wanted.
    new Image().src = links[(current + 1) % links.length].href;
  };
  previous.hidden = next.hidden = links.length < 2;

  wall.addEventListener("click", (event) => {
    const link = event.target.closest("a");
    if (!link || event.ctrlKey || event.metaKey || event.shiftKey) {
      return;
    }

    event.preventDefault();
    show(links.indexOf(link));
    dialog.showModal();
  });
  close.addEventListener("click", () => dialog.close());
  previous.addEventListener("click", () => show(current - 1));
  next.addEventListener("click", () => show(current + 1));
  dialog.addEventListener("close", () => links[current].focus());
  dialog.addEventListener("click", (event) => {
    if (event.target === dialog) {
      dialog.close();
    }
  });

  // From right to left, as the page is read.
  dialog.addEventListener("keydown", (event) => {
    if (event.key === "ArrowLeft") {
      show(current + 1);
    } else if (event.key === "ArrowRight") {
      show(current - 1);
    }
  });
  let from = null;
  dialog.addEventListener("pointerdown", (event) => {
    from = event.isPrimary ? event.clientX : null;
  });
  dialog.addEventListener("pointerup", (event) => {
    const way = from === null ? 0 : event.clientX - from;
    from = null;
    if (Math.abs(way) > 50 && links.length > 1) {
      show(current + (way > 0 ? 1 : -1));
    }
  });
  picture.draggable = false;
})();
