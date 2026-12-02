export function openFolderPicker(container) {
    const input = container?.querySelector('input[type="file"]');
    if (input) {
        input.click();
    }
}

export function getSelectedRelativePaths(container) {
    const input = container?.querySelector('input[type="file"]');
    if (!input || !input.files) {
        return [];
    }
    return Array.from(input.files).map(file => file.webkitRelativePath || file.name || '');
}

