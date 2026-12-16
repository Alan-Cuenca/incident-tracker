// A click inside the side menu closes it on small screens (the toggler is hidden on wide ones).
// Kept here because the content security policy blocks inline handlers.
document.addEventListener('click', function (e) {
    if (!e.target.closest('.nav-scrollable')) return;
    var toggler = document.querySelector('.navbar-toggler');
    if (toggler) toggler.click();
});
