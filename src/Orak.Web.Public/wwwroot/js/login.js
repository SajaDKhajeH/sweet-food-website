// The page of the code: sends a complete one by itself and offers another code only when the time of this one is up.
// Without it both buttons are simply there.
(() => {
  const form = document.querySelector("[data-code-form]");
  if (!form) {
    return;
  }

  const input = form.querySelector("[data-code-length]");
  let isSent = false;
  form.addEventListener("submit", () => {
    isSent = true;
  });
  input.addEventListener("input", () => {
    const digits = input.value.match(/\p{Nd}/gu) ?? [];
    if (!isSent && digits.length === Number(input.dataset.codeLength)) {
      form.requestSubmit();
    }
  });

  const line = document.querySelector("[data-countdown]");
  const time = line.querySelector("[data-countdown-time]");
  const resend = document.querySelector("[data-countdown-end]");
  const end = Date.now() + Number(line.dataset.countdown) * 1000;
  const two = new Intl.NumberFormat("fa-IR", { minimumIntegerDigits: 2 });
  const one = new Intl.NumberFormat("fa-IR");

  // By the clock, because a phone stops the timers of a page that nobody sees.
  const show = () => {
    const left = Math.max(0, Math.ceil((end - Date.now()) / 1000));
    line.hidden = left === 0;
    resend.hidden = left > 0;
    time.textContent = `${one.format(Math.floor(left / 60))}:${two.format(left % 60)}`;
    if (left > 0) {
      setTimeout(show, 1000);
    }
  };

  show();
})();
