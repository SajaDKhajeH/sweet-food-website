const dialog = document.getElementById("components-reconnect-modal");

dialog.addEventListener("components-reconnect-state-changed", (event) => {
  if (event.detail.state === "hide") {
    dialog.close();
  } else if (!dialog.open) {
    dialog.showModal();
  }
});
