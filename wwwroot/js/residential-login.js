(() => {
  const stage = document.querySelector(".residential-login");
  if (!stage) {
    return;
  }

  const tiles = [...stage.querySelectorAll(".residential-login-role")];
  const form = document.getElementById("portal-login-form");
  const userInput = form?.querySelector("input[name='Username']") || document.getElementById("Username");
  const passInput = form?.querySelector("input[name='Password']") || document.getElementById("Password");
  const roleInput = document.getElementById("selected-role");
  const kicker = document.getElementById("portal-login-kicker");
  const title = document.getElementById("portal-login-title");
  const lead = document.getElementById("portal-login-lead");
  const submit = document.getElementById("portal-login-submit");
  const hint = document.getElementById("portal-login-hint");
  const userIcon = document.getElementById("portal-user-icon");

  const staffAction = stage.getAttribute("data-staff-action") || "/Staff";
  const residentAction = stage.getAttribute("data-resident-action") || "/";

  const applyRole = (tile, { fillCredentials = true } = {}) => {
    if (!tile || !form) {
      return;
    }

    const role = tile.getAttribute("data-role") || "Admin";
    const portal = tile.getAttribute("data-portal") || "staff";
    const username = tile.getAttribute("data-demo-username") ?? "";
    const password = tile.getAttribute("data-demo-password") ?? "";

    for (const item of tiles) {
      const active = item === tile;
      item.classList.toggle("is-active", active);
      item.setAttribute("aria-selected", active ? "true" : "false");
    }

    stage.setAttribute("data-active-portal", portal);
    form.setAttribute("action", portal === "resident" ? residentAction : staffAction);

    if (roleInput) {
      roleInput.value = role;
    }

    if (kicker) {
      kicker.textContent = tile.getAttribute("data-kicker") || "";
    }

    if (title) {
      title.textContent = tile.getAttribute("data-title") || "";
    }

    if (lead) {
      lead.textContent = tile.getAttribute("data-lead") || "";
    }

    if (submit) {
      submit.textContent = tile.getAttribute("data-submit-label") || "Login";
      submit.classList.remove("btn-admin", "btn-resident");
      submit.classList.add(tile.getAttribute("data-btn-class") || "btn-admin");
    }

    if (userIcon) {
      userIcon.className =
        portal === "resident" ? "bi bi-buildings" : "bi bi-person-gear";
    }

    if (hint) {
      hint.hidden = portal === "resident";
    }

    if (fillCredentials) {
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
    }
  };

  for (const tile of tiles) {
    tile.addEventListener("click", (event) => {
      event.preventDefault();
      applyRole(tile, { fillCredentials: true });
    });
  }

  const initialRole = stage.getAttribute("data-selected-role") || "Admin";
  const initialTile =
    tiles.find(
      (tile) =>
        (tile.getAttribute("data-role") || "").toLowerCase() ===
        initialRole.toLowerCase()
    ) || tiles[0];

  const hasPostedValues =
    Boolean(userInput?.value?.trim()) || Boolean(passInput?.value);

  applyRole(initialTile, { fillCredentials: !hasPostedValues });
})();
