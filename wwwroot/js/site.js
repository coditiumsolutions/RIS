(() => {
  const body = document.body;
  if (!body) {
    return;
  }

  const sidebarToggle = document.querySelector("[data-sidebar-toggle]");
  const sidebarBackdrop = document.querySelector("[data-sidebar-backdrop]");
  const storageKey = "rp.sidebar.collapsed";

  // Collapse/expand from tablet widths up; phones keep the off-canvas drawer.
  const isDesktop = () => window.matchMedia("(min-width: 768px)").matches;
  // Prefer collapsed nav on tablet widths so desk/list content has room.
  const isTabletWidth = () => window.matchMedia("(min-width: 768px) and (max-width: 1024px)").matches;

  const applyStoredCollapse = () => {
    if (!isDesktop()) {
      body.classList.remove("sidebar-collapsed");
      return;
    }

    const stored = localStorage.getItem(storageKey);
    if (stored === "1" || (stored === null && isTabletWidth())) {
      body.classList.add("sidebar-collapsed");
    } else {
      body.classList.remove("sidebar-collapsed");
    }
  };

  const closeMobileSidebar = () => {
    body.classList.remove("sidebar-open");
  };

  if (sidebarToggle) {
    applyStoredCollapse();

    sidebarToggle.addEventListener("click", () => {
      if (isDesktop()) {
        body.classList.toggle("sidebar-collapsed");
        localStorage.setItem(storageKey, body.classList.contains("sidebar-collapsed") ? "1" : "0");
        return;
      }

      body.classList.toggle("sidebar-open");
    });
  }

  if (sidebarBackdrop) {
    sidebarBackdrop.addEventListener("click", closeMobileSidebar);
  }

  document.querySelectorAll("[data-nav-group-toggle]").forEach((button) => {
    button.addEventListener("click", () => {
      const group = button.closest(".nav-group");
      if (!group) {
        return;
      }

      const items = group.querySelector(".nav-group-items");
      const expanded = button.getAttribute("aria-expanded") === "true";
      const nextExpanded = !expanded;

      button.setAttribute("aria-expanded", nextExpanded ? "true" : "false");
      group.classList.toggle("open", nextExpanded);
      if (items) {
        items.hidden = !nextExpanded;
      }
    });
  });

  const moduleNav = document.querySelector("[data-module-nav]");
  const moduleSidebar = document.querySelector("[data-module-sidebar]");
  const moduleHeading = document.querySelector("[data-module-heading]");
  if (moduleNav && moduleSidebar) {
    const setModuleHeading = (title) => {
      if (!moduleHeading) {
        return;
      }

      const text = (title || "").trim();
      moduleHeading.textContent = text;
      moduleHeading.hidden = !text;
    };

    const showModulePanel = (moduleName, title) => {
      if (!moduleName) {
        return;
      }

      moduleSidebar.querySelectorAll("[data-nav-panel]").forEach((panel) => {
        const match = panel.getAttribute("data-nav-panel") === moduleName;
        panel.hidden = !match;
        panel.classList.toggle("is-active", match);
      });

      moduleNav.querySelectorAll("[data-nav-module]").forEach((link) => {
        link.classList.toggle("active", link.getAttribute("data-nav-module") === moduleName);
      });

      const activeLink = moduleNav.querySelector(`[data-nav-module="${moduleName}"]`);
      const headingTitle = title
        || activeLink?.getAttribute("data-module-title")
        || activeLink?.getAttribute("aria-label")
        || activeLink?.getAttribute("title")
        || "";
      setModuleHeading(headingTitle);

      body.setAttribute("data-nav-module", moduleName);
      if (isDesktop()) {
        body.classList.remove("sidebar-open");
      } else {
        body.classList.add("sidebar-open");
      }
    };

    moduleNav.querySelectorAll("[data-nav-module]").forEach((link) => {
      link.addEventListener("click", (event) => {
        const moduleName = link.getAttribute("data-nav-module");
        if (!moduleName || !moduleSidebar.querySelector(`[data-nav-panel="${moduleName}"]`)) {
          return;
        }

        event.preventDefault();
        showModulePanel(moduleName, link.getAttribute("data-module-title") || link.textContent);
      });
    });
  }

  window.addEventListener("resize", () => {
    if (isDesktop()) {
      closeMobileSidebar();
      applyStoredCollapse();
    } else {
      body.classList.remove("sidebar-collapsed");
    }
  });

  document.querySelectorAll("[data-password-toggle]").forEach((button) => {
    button.addEventListener("click", () => {
      const targetId = button.getAttribute("data-password-toggle");
      const input = targetId ? document.getElementById(targetId) : null;
      if (!input) {
        return;
      }

      const show = input.getAttribute("type") === "password";
      input.setAttribute("type", show ? "text" : "password");
      button.setAttribute("aria-label", show ? "Hide password" : "Show password");
      button.setAttribute("aria-pressed", show ? "true" : "false");

      const icon = button.querySelector("i");
      if (icon) {
        icon.classList.toggle("bi-eye", !show);
        icon.classList.toggle("bi-eye-slash", show);
      }
    });
  });

  document.querySelectorAll("[data-history-back]").forEach((button) => {
    button.addEventListener("click", () => {
      window.history.back();
    });
  });

  const readConfirmAttrs = (form, trigger) => {
    const title =
      trigger.getAttribute("data-confirm-title") ||
      form.getAttribute("data-confirm-title") ||
      "";
    const text =
      trigger.getAttribute("data-confirm-text") ||
      trigger.getAttribute("data-confirm") ||
      form.getAttribute("data-confirm-text") ||
      "";
    const confirmText =
      trigger.getAttribute("data-confirm-ok") ||
      form.getAttribute("data-confirm-ok") ||
      "Confirm";
    const cancelText =
      trigger.getAttribute("data-confirm-cancel") ||
      form.getAttribute("data-confirm-cancel") ||
      "Cancel";
    const icon =
      trigger.getAttribute("data-confirm-icon") ||
      form.getAttribute("data-confirm-icon") ||
      "question";

    return { title, text, confirmText, cancelText, icon };
  };

  const askConfirm = async ({ title, text, confirmText, cancelText, icon }) => {
    if (typeof Swal !== "undefined" && typeof Swal.fire === "function") {
      const result = await Swal.fire({
        title: title || "Are you sure?",
        text: text || undefined,
        icon,
        showCancelButton: true,
        focusCancel: true,
        reverseButtons: true,
        confirmButtonText: confirmText,
        cancelButtonText: cancelText
      });
      return result.isConfirmed === true;
    }

    return window.confirm([title, text].filter(Boolean).join("\n"));
  };

  const photoActionLabel = (photoKind, confirmText) => {
    const kind = (photoKind || "").toLowerCase();
    if (kind === "checkout") {
      return "Check Out";
    }
    if (kind === "checkin") {
      return "Check In";
    }
    return confirmText || "Confirm";
  };

  // One popup for data-confirm-photo: action / action+photo / cancel.
  const askPhotoConfirm = async ({ title, text, confirmText, cancelText, icon, photoKind }) => {
    const action = photoActionLabel(photoKind, confirmText);
    const photoAction = `${action} & Take Photo`;

    if (typeof Swal === "undefined" || typeof Swal.fire !== "function") {
      const takePhoto = window.confirm([title, text, "OK = with photo, Cancel = without photo (or abort)."].filter(Boolean).join("\n"));
      if (takePhoto) {
        return { takePhoto: true };
      }
      return window.confirm([title, text].filter(Boolean).join("\n"))
        ? { withoutPhoto: true }
        : { cancelled: true };
    }

    const result = await Swal.fire({
      title: title || "Are you sure?",
      text: text || undefined,
      icon: icon || "question",
      showDenyButton: true,
      showCancelButton: true,
      focusCancel: true,
      reverseButtons: false,
      confirmButtonText: action,
      denyButtonText: photoAction,
      cancelButtonText: cancelText || "Cancel",
      // Deny is the photo path, not a destructive action — avoid Swal's default red.
      denyButtonColor: "#2457a7",
      customClass: {
        popup: "swal-photo-confirm",
        actions: "swal-photo-actions",
        confirmButton: "swal-photo-confirm-btn",
        denyButton: "swal-photo-deny-btn",
        cancelButton: "swal-photo-cancel-btn"
      },
      buttonsStyling: true
    });

    if (result.isConfirmed) {
      return { withoutPhoto: true };
    }
    if (result.isDenied) {
      return { takePhoto: true };
    }
    return { cancelled: true };
  };

  // Event delegation so dynamically rendered Check In/Out forms also get confirms.
  document.addEventListener("submit", async (event) => {
    const form = event.target;
    if (!(form instanceof HTMLFormElement)) {
      return;
    }

    if (form.dataset.swalConfirmed === "1") {
      delete form.dataset.swalConfirmed;
      return;
    }

    const trigger = event.submitter instanceof HTMLElement
      ? event.submitter
      : form.querySelector("[type='submit']");

    if (!(trigger instanceof HTMLElement)) {
      return;
    }

    const attrs = readConfirmAttrs(form, trigger);
    if (!attrs.title && !attrs.text) {
      return;
    }

    event.preventDefault();
    event.stopPropagation();

    const photoKind =
      trigger.getAttribute("data-confirm-photo") ||
      form.getAttribute("data-confirm-photo") ||
      "";

    if (photoKind) {
      const choice = await askPhotoConfirm({ ...attrs, photoKind });
      if (choice.cancelled) {
        return;
      }

      if (choice.takePhoto && window.VisitorCamera && typeof window.VisitorCamera.captureOptional === "function") {
        const photoResult = await window.VisitorCamera.captureOptional(photoKind);
        if (photoResult && photoResult.cancelled) {
          return;
        }
        if (photoResult && photoResult.blob) {
          window.VisitorCamera.attachPhotoToForm(form, photoResult.blob);
        } else if (typeof window.VisitorCamera.attachPhotoToForm === "function") {
          // Camera unavailable → user chose continue without photo.
          window.VisitorCamera.attachPhotoToForm(form, null);
        }
      } else if (typeof window.VisitorCamera?.attachPhotoToForm === "function") {
        window.VisitorCamera.attachPhotoToForm(form, null);
      }
    } else {
      const confirmed = await askConfirm(attrs);
      if (!confirmed) {
        return;
      }
    }

    form.dataset.swalConfirmed = "1";
    if (typeof form.requestSubmit === "function") {
      form.requestSubmit(trigger);
    } else {
      form.submit();
    }
  });

  document.addEventListener("click", (event) => {
    const trigger = event.target instanceof Element
      ? event.target.closest("[data-visitor-photo-open]")
      : null;
    if (!(trigger instanceof HTMLElement)) {
      return;
    }
    event.preventDefault();
    const url = trigger.getAttribute("href") || trigger.getAttribute("data-visitor-photo-open");
    if (!url) {
      return;
    }
    const title = trigger.getAttribute("data-visitor-photo-title") || "Photo";
    if (typeof Swal !== "undefined" && typeof Swal.fire === "function") {
      Swal.fire({
        title,
        imageUrl: url,
        imageAlt: title,
        confirmButtonText: "Close",
        width: "min(96vw, 720px)"
      });
      return;
    }
    window.open(url, "_blank", "noopener");
  });

  document.querySelectorAll("tr.table-row-link[data-href]").forEach((row) => {
    const go = () => {
      const href = row.getAttribute("data-href");
      if (href) {
        window.location.href = href;
      }
    };
    const openMode = (row.getAttribute("data-open-mode") || "click").toLowerCase();
    if (openMode === "dblclick") {
      row.addEventListener("dblclick", go);
    } else {
      row.addEventListener("click", (event) => {
        if (event.target.closest("a, button, input, select, textarea, label, form")) {
          return;
        }
        go();
      });
    }
    row.addEventListener("keydown", (event) => {
      if (event.key === "Enter" || event.key === " ") {
        event.preventDefault();
        go();
      }
    });
  });
})();

