// Ergonomics helper for internal portal navigation (sidebar rail persistence & mobile drawer scroll lock).
const STORAGE_KEY = "portal.sidebar.collapsed";

export function getSidebarCollapsed() {
    try {
        return window.localStorage.getItem(STORAGE_KEY) === "1";
    } catch {
        return false;
    }
}

export function setSidebarCollapsed(collapsed) {
    try {
        window.localStorage.setItem(STORAGE_KEY, collapsed ? "1" : "0");
    } catch {
        // Ignore storage restrictions (e.g. private browsing)
    }
}

export function setDrawerOpen(isOpen) {
    try {
        document.body.classList.toggle("nav-drawer-open", !!isOpen);
    } catch {
        // Ignore non-browser contexts
    }
}
