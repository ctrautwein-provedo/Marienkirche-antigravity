// Lightweight helper for PWA App Icon Badge & smartphone standby/tab-return resync.
let visibilityCleanup = null;

export async function setAppBadge(count) {
    try {
        const value = Number.isFinite(count) ? Math.max(0, Math.floor(count)) : 0;
        if (value > 0 && typeof navigator.setAppBadge === "function") {
            await navigator.setAppBadge(value);
        } else if (value === 0 && typeof navigator.clearAppBadge === "function") {
            await navigator.clearAppBadge();
        }
    } catch {
        // Ignore unsupported platforms or permission restrictions
    }
}

export function registerVisibilitySync(dotNetRef) {
    unregisterVisibilitySync();

    let lastTriggered = 0;
    const triggerRefresh = () => {
        if (document.visibilityState && document.visibilityState !== "visible") {
            return;
        }
        const now = Date.now();
        if (now - lastTriggered < 800) {
            return;
        }
        lastTriggered = now;
        dotNetRef.invokeMethodAsync("OnAppVisibilityRestoredAsync").catch(() => {
            // Circuit might be reconnecting or disposed
        });
    };

    const onVisibilityChange = () => {
        if (document.visibilityState === "visible") {
            triggerRefresh();
        }
    };

    document.addEventListener("visibilitychange", onVisibilityChange);
    window.addEventListener("focus", triggerRefresh);
    window.addEventListener("online", triggerRefresh);

    visibilityCleanup = () => {
        document.removeEventListener("visibilitychange", onVisibilityChange);
        window.removeEventListener("focus", triggerRefresh);
        window.removeEventListener("online", triggerRefresh);
    };
}

export function unregisterVisibilitySync() {
    if (typeof visibilityCleanup === "function") {
        visibilityCleanup();
        visibilityCleanup = null;
    }
}
