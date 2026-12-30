document.addEventListener('click', (event) => {
    const opener = event.target.closest('[data-open-dialog]');
    if (!opener) return;

    const dialog = document.getElementById(opener.dataset.openDialog);
    if (!dialog) return;

    if (typeof dialog.showModal === 'function') dialog.showModal();
    else dialog.setAttribute('open', '');
});

document.addEventListener('click', async (event) => {
    const button = event.target.closest('[data-copy-target]');
    if (!button) return;

    const input = document.getElementById(button.dataset.copyTarget);
    if (!input) return;

    const label = button.querySelector('[data-copy-label]');
    const originalText = label?.textContent ?? '';
    const showResult = (text) => {
        if (label) label.textContent = text;
        window.setTimeout(() => {
            if (label) label.textContent = originalText;
            button.classList.remove('btn-success');
        }, 1600);
    };

    try {
        if (navigator.clipboard && window.isSecureContext) {
            await navigator.clipboard.writeText(input.value);
        } else {
            input.focus();
            input.select();
            input.setSelectionRange(0, input.value.length);
            if (!document.execCommand('copy')) throw new Error('copy failed');
        }
        button.classList.add('btn-success');
        showResult('Copied');
    } catch {
        input.focus();
        input.select();
        input.setSelectionRange(0, input.value.length);
        showResult('Select + copy');
    }
});
