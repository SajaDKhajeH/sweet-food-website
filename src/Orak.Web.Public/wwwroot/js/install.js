// Offers to put the site on the screen of a phone. Android tells when it can and does it itself; an iPhone tells nothing
// and can only be explained. The bar comes after a few pages, never inside a purchase, and once closed never again.
(() => {
  const storeKey = "install-hint";
  const over = "over";
  const pagesFirst = 3;
  const isInstalled = matchMedia("(display-mode: standalone)").matches || navigator.standalone === true;
  const isPhone = matchMedia("(max-width: 47.99rem)").matches;
  if (isInstalled || !isPhone) {
    return;
  }

  const read = () => {
    try {
      return localStorage.getItem(storeKey) ?? "0";
    } catch {
      // Nothing can be remembered here, so it would come back on every page.
      return over;
    }
  };

  const bar = document.querySelector("[data-install]");
  if (bar && read() !== over) {
    localStorage.setItem(storeKey, String(Number(read()) + 1));
  }

  const close = () => {
    localStorage.setItem(storeKey, over);
    if (bar) {
      bar.hidden = true;
    }
  };

  const offer = (way) => {
    if (!bar || read() === over || Number(read()) < pagesFirst) {
      return false;
    }

    for (const part of bar.querySelectorAll(`[data-install-on="${way}"]`)) {
      part.hidden = false;
    }

    bar.hidden = false;
    return true;
  };

  bar?.querySelector("[data-install-close]").addEventListener("click", close);
  addEventListener("appinstalled", close);

  addEventListener("beforeinstallprompt", (event) => {
    // Otherwise the browser may lay its own bar over the button of a purchase.
    event.preventDefault();
    if (offer("android")) {
      // The browser asks once for each event, whatever the answer.
      bar.querySelector("[data-install-now]").addEventListener("click", () => {
        close();
        event.prompt();
      }, { once: true });
    }
  });

  // The browsers inside other apps, which lack the word Safari, cannot do it.
  if (/iPhone/.test(navigator.userAgent) && /Safari\//.test(navigator.userAgent)) {
    offer("iphone");
  }
})();
