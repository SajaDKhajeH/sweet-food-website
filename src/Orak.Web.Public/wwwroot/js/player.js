// The film of a private link: its own buttons, the whole screen for the film together with the number over it, and a stop when
// somebody takes that number away. It cannot keep a second camera or a screen recorder from filming; the number is for that.
(() => {
  const player = document.querySelector("[data-player]");
  if (!player) {
    return;
  }

  const film = player.querySelector("[data-film]");
  const marks = player.querySelector("[data-marks]");
  const message = player.querySelector("[data-message]");
  const large = player.querySelector("[data-large-button]");
  const texts = player.dataset;
  const isVideo = film instanceof HTMLVideoElement;

  // An iPhone enlarges only the film itself, so there the page makes room for the frame.
  const canEnlarge = Boolean(player.requestFullscreen);
  const isLarge = () => document.fullscreenElement === player || player.classList.contains("player--large");
  const showLarge = () => {
    large.setAttribute("aria-label", isLarge() ? texts.small : texts.large);
    document.documentElement.classList.toggle("has-large-player", player.classList.contains("player--large"));
  };
  const enlarge = async () => {
    if (!canEnlarge) {
      player.classList.toggle("player--large");
      showLarge();
      return;
    }

    if (isLarge()) {
      await document.exitFullscreen();
      return;
    }

    await player.requestFullscreen();
    // A film is wide; where the screen cannot be turned nothing happens.
    screen.orientation?.lock?.("landscape").catch(() => {});
  };
  large.hidden = false;
  large.addEventListener("click", enlarge);
  document.addEventListener("fullscreenchange", showLarge);
  player.addEventListener("contextmenu", (event) => event.preventDefault());

  const text = marks.textContent;
  const count = marks.children.length;
  let isStopped = false;
  const stop = () => {
    if (isStopped) {
      return;
    }

    isStopped = true;
    message.hidden = false;
    if (isVideo) {
      film.pause();
    }
    film.removeAttribute("src");
    film.remove();
  };
  const isSeen = (element) => {
    const style = getComputedStyle(element);
    return style.display !== "none" && style.visibility === "visible" && Number(style.opacity) > 0.15 && element.offsetWidth > 0;
  };
  const check = () => {
    if (!player.contains(marks) || marks.textContent !== text || marks.children.length !== count
      || !isSeen(marks) || !Array.from(marks.children).every(isSeen)) {
      stop();
    }
  };
  new MutationObserver(check).observe(player, { subtree: true, childList: true, characterData: true, attributes: true, attributeFilter: ["class", "style", "hidden"] });
  setInterval(check, 2000);

  if (!isVideo) {
    return;
  }

  const start = player.querySelector("[data-start]");
  const bar = player.querySelector("[data-bar]");
  const toggle = player.querySelector("[data-toggle]");
  const time = player.querySelector("[data-time]");
  const place = player.querySelector("[data-place]");
  const mute = player.querySelector("[data-mute-button]");
  const steps = Number(place.max);
  const number = new Intl.NumberFormat("fa-IR", { useGrouping: false });
  const two = new Intl.NumberFormat("fa-IR", { minimumIntegerDigits: 2 });
  const clock = (seconds) => {
    const whole = Math.floor(seconds || 0);
    const [hours, minutes, rest] = [Math.floor(whole / 3600), Math.floor(whole / 60) % 60, whole % 60];
    return hours > 0 ? `${number.format(hours)}:${two.format(minutes)}:${two.format(rest)}` : `${number.format(minutes)}:${two.format(rest)}`;
  };

  let isMoving = false;
  let quiet = 0;
  const showBar = () => {
    player.classList.remove("player--quiet");
    clearTimeout(quiet);
    quiet = setTimeout(() => player.classList.toggle("player--quiet", !film.paused && !isMoving && !bar.contains(document.activeElement?.matches(":focus-visible") ? document.activeElement : null)), 2500);
  };
  const show = () => {
    player.classList.toggle("player--playing", !film.paused);
    toggle.setAttribute("aria-label", film.paused ? texts.play : texts.pause);
    player.classList.toggle("player--muted", film.muted);
    mute.setAttribute("aria-label", film.muted ? texts.sound : texts.mute);
    showBar();
  };
  const showPlace = () => {
    if (!isMoving && film.duration > 0) {
      place.value = String(Math.round(film.currentTime / film.duration * steps));
    }
    time.textContent = `${clock(isMoving ? place.value / steps * film.duration : film.currentTime)} / ${clock(film.duration)}`;
    place.setAttribute("aria-valuetext", time.textContent);
  };
  const play = () => (film.paused ? film.play().catch(() => {}) : film.pause());
  const move = (seconds) => {
    film.currentTime = Math.min(Math.max(0, film.currentTime + seconds), film.duration || 0);
  };

  start.addEventListener("click", () => {
    start.hidden = true;
    bar.hidden = false;
    play();
  });
  film.addEventListener("click", () => (start.hidden ? play() : start.click()));
  film.addEventListener("dblclick", enlarge);
  toggle.addEventListener("click", play);
  mute.addEventListener("click", () => {
    film.muted = !film.muted;
  });
  place.addEventListener("input", () => {
    isMoving = true;
    showPlace();
  });
  place.addEventListener("change", () => {
    film.currentTime = place.value / steps * film.duration;
    isMoving = false;
  });
  for (const name of ["play", "pause", "volumechange", "ended"]) {
    film.addEventListener(name, show);
  }
  for (const name of ["timeupdate", "loadedmetadata", "seeked"]) {
    film.addEventListener(name, showPlace);
  }
  for (const name of ["pointermove", "pointerdown", "focusin"]) {
    player.addEventListener(name, showBar);
  }
  film.addEventListener("waiting", () => player.classList.add("player--waiting"));
  film.addEventListener("playing", () => player.classList.remove("player--waiting"));

  // The link has ended meanwhile, or there is no connection.
  film.addEventListener("error", () => {
    if (!isStopped) {
      message.hidden = false;
      player.classList.remove("player--waiting");
    }
  });

  document.addEventListener("keydown", (event) => {
    if (start.hidden === false || event.ctrlKey || event.metaKey || event.altKey || event.target.closest("a, button, input")) {
      if (event.key === "Escape" && player.classList.contains("player--large")) {
        enlarge();
      }
      return;
    }

    const keys = { " ": play, k: play, ArrowRight: () => move(5), ArrowLeft: () => move(-5), m: () => mute.click(), f: enlarge };
    if (keys[event.key]) {
      event.preventDefault();
      keys[event.key]();
    }
  });
  showPlace();
})();
