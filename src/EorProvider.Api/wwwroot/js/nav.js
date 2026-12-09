// Closes the header "Services" menu (<details>) on Escape or a click outside it. The menu works without this script.
(() => {
    const menus = document.querySelectorAll("details.site-nav-menu");
    const close = (except) => menus.forEach((m) => { if (m !== except) m.open = false; });
    document.addEventListener("click", (e) => close(e.target.closest("details.site-nav-menu")));
    document.addEventListener("keydown", (e) => {
        if (e.key === "Escape") {
            const open = [...menus].find((m) => m.open);
            close(null);
            open?.querySelector("summary")?.focus();
        }
    });
})();
