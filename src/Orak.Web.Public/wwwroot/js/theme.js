// Light or dark (DESIGN-SYSTEM.md §2.1). Stands in the head and is not deferred, so that no page is seen in the wrong colours
// first. As the device has it, until the visitor presses the switch; the server never knows, so everybody gets the same page.
(() => {
  const storeKey = "theme";
  const root = document.documentElement;
  const device = matchMedia("(prefers-color-scheme: dark)");
  let chosen = null;

  const read = () => {
    try {
      chosen = localStorage.getItem(storeKey);
    } catch {
      // Nothing can be remembered here: what was pressed counts for this page only.
    }
  };

  const show = () => {
    const theme = chosen ?? (device.matches ? "dark" : "light");
    if (theme !== root.dataset.theme) {
      root.dataset.theme = theme;
      document.dispatchEvent(new Event("themechange"));
    }
  };

  const refresh = () => {
    read();
    show();
  };

  refresh();
  device.addEventListener("change", show);

  // Changed in another tab, or on a later page than the one that comes back.
  addEventListener("storage", refresh);
  addEventListener("pageshow", refresh);

  document.addEventListener("click", (event) => {
    if (!event.target.closest("[data-theme-switch]")) {
      return;
    }

    const next = root.dataset.theme === "dark" ? "light" : "dark";

    // Back to what the device has: from now on it decides again.
    chosen = next === (device.matches ? "dark" : "light") ? null : next;
    try {
      if (chosen) {
        localStorage.setItem(storeKey, chosen);
      } else {
        localStorage.removeItem(storeKey);
      }
    } catch {
      // As above.
    }

    show();
  });
})();
