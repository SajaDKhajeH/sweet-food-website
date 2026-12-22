const dialog = document.getElementById("components-reconnect-modal");

dialog.addEventListener("components-reconnect-state-changed", (event) => {
  if (event.detail.state === "hide") {
    dialog.close();
  } else if (!dialog.open) {
    dialog.showModal();
  }
});

// The link's empty href means the base URL "/", which is not the current page and not open to every role.
dialog.querySelector(".reconnect__reload").addEventListener("click", (event) => {
  event.preventDefault();
  location.reload();
});
