export function capturePointer(element, pointerId) {
    try {
        if (element && element.setPointerCapture) {
            element.setPointerCapture(pointerId);
        }
    } catch {
        // Ignore if pointer already released
    }
}

export function releasePointer(element, pointerId) {
    try {
        if (element && element.hasPointerCapture && element.hasPointerCapture(pointerId)) {
            element.releasePointerCapture(pointerId);
        }
    } catch {
        // Ignore
    }
}

export function getBoundingClientRect(element) {
    if (!element) {
        return { left: 0, top: 0, width: 0, height: 0 };
    }
    const rect = element.getBoundingClientRect();
    return {
        left: rect.left,
        top: rect.top,
        width: rect.width,
        height: rect.height
    };
}

export async function copyToClipboard(text) {
    if (navigator.clipboard && navigator.clipboard.writeText) {
        await navigator.clipboard.writeText(text);
        return true;
    }
    return false;
}

export function downloadTextFile(fileName, content) {
    const blob = new Blob([content], { type: "text/sql;charset=utf-8" });
    const url = URL.createObjectURL(blob);
    const a = document.createElement("a");
    a.href = url;
    a.download = fileName;
    document.body.appendChild(a);
    a.click();
    document.body.removeChild(a);
    URL.revokeObjectURL(url);
}

export function replaceUrlHash(fragment) {
    const clean = fragment ? "#" + fragment.replace(/^#/, "") : window.location.pathname + window.location.search;
    window.history.replaceState(null, "", clean);
}

export function registerHashChangeListener(dotNetRef) {
    const handler = () => {
        dotNetRef.invokeMethodAsync("OnBrowserHashChanged", window.location.hash);
    };
    window.addEventListener("hashchange", handler);
}