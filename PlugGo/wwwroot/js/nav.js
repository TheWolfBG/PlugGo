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

    // ===== Requests badge =====
    const badge = document.getElementById('req-badge');

    async function refreshBadge() {
        if (!badge) return;
        try {
            const res = await fetch('/StationRequests/CountNew', { credentials: 'same-origin' });
            if (!res.ok) return;
            const data = await res.json();
            const n = Number(data?.count || 0);
            if (n > 0) {
                badge.textContent = n > 99 ? '99+' : String(n);
                badge.style.display = '';
            } else {
                badge.style.display = 'none';
            }
        } catch { /* ignore */ }
    }

    // ако сме на /StationRequests – маркираме за видяно и после рефрешваме баджа
    async function markSeenIfOnRequests() {
        if (!/\/StationRequests(\/|$)/i.test(location.pathname)) return;
        try {
            await fetch('/StationRequests/MarkSeen', { method: 'POST', credentials: 'same-origin' });
            // освежи баджа след маркиране
            refreshBadge();
        } catch { /* ignore */ }
    }

    // старт + периодично опресняване
    refreshBadge();
    markSeenIfOnRequests();
    setInterval(refreshBadge, 30000); // на всеки 30 сек.
})();
