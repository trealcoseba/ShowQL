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