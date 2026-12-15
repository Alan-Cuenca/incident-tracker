// Show / hide password on the static-rendered account pages.
document.addEventListener('click', function (e) {
    var button = e.target.closest('[data-toggle-password]');
    if (!button) return;
    var input = document.getElementById(button.getAttribute('data-toggle-password'));
    if (!input) return;
    var show = input.type === 'password';
    input.type = show ? 'text' : 'password';
    button.setAttribute('aria-pressed', show ? 'true' : 'false');
    button.setAttribute('aria-label', show ? 'Ocultar contraseña' : 'Mostrar contraseña');
});
