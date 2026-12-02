// Returns where the stage is on the screen, so Blazor can turn the pointer position into percent.
export function getRect(element) {
        const rect = element.getBoundingClientRect();
        return { left: rect.left, top: rect.top, width: rect.width, height: rect.height };
}
