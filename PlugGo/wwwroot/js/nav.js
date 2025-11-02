(function () {
    // active link
    var path = location.pathname.toLowerCase();
    document.querySelectorAll('.pg-link[data-path]').forEach(function (a) {
        var p = (a.getAttribute('data-path') || '').toLowerCase();
        if (p && (path === p || (p !== '/' && path.startsWith(p)))) {
            a.classList.add('is-active');
        }
    });

    // shadow on scroll
    var nav = document.querySelector('.pg-nav');
    var onScroll = function () {
        if (!nav) return;
        if (window.scrollY > 6) nav.classList.add('pg-nav--scrolled');
        else nav.classList.remove('pg-nav--scrolled');
    };
    onScroll(); window.addEventListener('scroll', onScroll, { passive: true });
})();
