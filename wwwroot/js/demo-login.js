(() => {
  const buttons = [...document.querySelectorAll(".js-fill-demo-credentials")];
  if (buttons.length === 0) {
    return;
  }

  const findField = (root, id, name) =>
    root.querySelector(`#${id}`) ||
    root.querySelector(`input[name='${name}']`) ||
    document.getElementById(id) ||
    document.querySelector(`input[name='${name}']`);

  const fill = (button) => {
    const username = button.getAttribute("data-demo-username") ?? "";
    const password = button.getAttribute("data-demo-password") ?? "";
    const root = button.closest(".login-card") || button.closest("form") || document;
    const userInput = findField(root, "Username", "Username");
    const passInput = findField(root, "Password", "Password");

    if (!userInput && !passInput) {
      return;
    }

    if (userInput) {
      userInput.value = username;
      userInput.dispatchEvent(new Event("input", { bubbles: true }));
      userInput.dispatchEvent(new Event("change", { bubbles: true }));
    }

    if (passInput) {
      passInput.value = password;
      passInput.dispatchEvent(new Event("input", { bubbles: true }));
      passInput.dispatchEvent(new Event("change", { bubbles: true }));
    }

    userInput?.focus();
  };

  for (const button of buttons) {
    button.addEventListener("click", (event) => {
      event.preventDefault();
      fill(button);
    });
  }
})();
