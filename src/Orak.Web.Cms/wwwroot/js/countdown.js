// The time a one-time code is still valid; another one can be asked for when it is over.
const line = document.querySelector("[data-countdown]");
const button = document.querySelector("[data-countdown-end]");

if (line && button) {
  const time = line.querySelector("[data-countdown-time]");
  const end = Date.now() + Number(line.dataset.countdown) * 1000;
  const digits = new Intl.NumberFormat("fa-IR", { minimumIntegerDigits: 2 });

  const show = () => {
    const left = Math.max(0, Math.ceil((end - Date.now()) / 1000));
    time.textContent = `${digits.format(Math.floor(left / 60))}:${digits.format(left % 60)}`;
    line.hidden = left === 0;
    button.hidden = left > 0;
    if (left === 0) {
      clearInterval(timer);
    }
  };

  const timer = setInterval(show, 1000);
  show();
}
