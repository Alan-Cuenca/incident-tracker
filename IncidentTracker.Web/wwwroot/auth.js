// Show / hide password on the static-rendered account pages.
document.addEventListener('click', function (e) {
    var button = e.target.closest('[data-toggle-password]');
    if (!button) return;
    var input = document.getElementById(button.getAttribute('data-toggle-password'));
    if (!input) return;
    var show = input.type === 'password';
    input.type = show ? 'text' : 'password';
    button.setAttribute('aria-pressed', show ? 'true' : 'false');
    // Both labels come from the page, already in its language.
    if (!button.dataset.labelShow) button.dataset.labelShow = button.getAttribute('aria-label');
    button.setAttribute('aria-label', show ? button.dataset.labelHide : button.dataset.labelShow);
});
