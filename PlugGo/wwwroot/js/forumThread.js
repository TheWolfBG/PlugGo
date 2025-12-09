// Chat UI + модерация ⋯ с вътрешен модал (не browser prompt), бан-банер, правилен timestamp при edit
(function () {
    const topicId = (window.forumTopicId ?? '').toString();

    // Флаг от Razor – true за Admin / ForumModerator / Owner
    const canModerateGlobal = !!window.canModerate;

    const listEl = document.getElementById('messages');
    const tpl = document.getElementById('tpl-msg');
    const form = document.getElementById('composer');
    const input = document.getElementById('msgInput');
    const cancelBtn = document.getElementById('editCancelBtn');

    const currentUserId = window.currentUserId || null;
    const role = window.currentUserRole || {};
    const isOwner = !!role.isOwner;
    const isAdmin = !!role.isAdmin;
    const isMod = !!role.isForumMod;

    let editingId = null;

    const nearBottom = (el, px = 120) => el.scrollHeight - el.scrollTop - el.clientHeight < px;
    const scrollBottom = (force = false) => { if (force || nearBottom(listEl, 300)) listEl.scrollTop = listEl.scrollHeight; };
    const human = d => new Date(d).toLocaleString();

    // ---------- mini-modal ----------
    function modal(html) {
        const wrap = document.createElement('div');
        wrap.className = 'pg-modal';
        wrap.innerHTML = `
      <div class="pg-modal__backdrop"></div>
      <div class="pg-modal__dialog">
        <div class="pg-modal__content">
          ${html}
        </div>
      </div>`;
        document.body.appendChild(wrap);
        const close = () => wrap.remove();
        wrap.querySelector('.pg-modal__backdrop').addEventListener('click', close);
        return { root: wrap, close };
    }

    function chooseTimeout() {
        return new Promise(resolve => {
            const { root, close } = modal(`
        <h3 class="pg-modal__title">Таймаут</h3>
        <div class="pg-modal__body">
          <div class="pg-field">
            <label>Продължителност</label>
            <div class="pg-radio">
              <label><input type="radio" name="tmh" value="1"  checked> 1 час</label>
              <label><input type="radio" name="tmh" value="6"> 6 часа</label>
              <label><input type="radio" name="tmh" value="24"> 24 часа</label>
              <label><input type="radio" name="tmh" value="168"> 7 дни</label>
            </div>
          </div>
          <div class="pg-field">
            <label>Причина (по желание)</label>
            <input type="text" class="pg-input" name="reason" placeholder="Причина">
          </div>
        </div>
        <div class="pg-modal__footer">
          <button class="pg-btn pg-ghost" data-cancel>Отказ</button>
          <button class="pg-btn" data-ok>OK</button>
        </div>
      `);
            root.querySelector('[data-cancel]').onclick = () => { close(); resolve(null); };
            root.querySelector('[data-ok]').onclick = () => {
                const hours = parseInt(root.querySelector('input[name="tmh"]:checked').value, 10);
                const reason = root.querySelector('input[name="reason"]').value || '';
                close();
                resolve({ hours, reason });
            };
        });
    }
    // --------------------------------

    function hideAllMenus() {
        document.querySelectorAll('.msg .menu .list').forEach(l => l.remove());
        document.querySelectorAll('.msg .menu-btn').forEach(b => b.setAttribute('aria-expanded', 'false'));
    }
    document.addEventListener('click', hideAllMenus);

    async function fetchMessages() {
        const res = await fetch(`/api/forum/topic/${topicId}/messages?t=${Date.now()}`, { cache: 'no-store' });
        if (!res.ok) return [];
        return await res.json();
    }

    function enterEdit(id, raw, bubble) {
        editingId = id;
        input.value = raw || '';
        input.focus();
        input.setSelectionRange(input.value.length, input.value.length);
        cancelBtn.hidden = false;
        form.classList.add('editing');
        document.querySelectorAll('.bubble').forEach(b => b.classList.remove('is-editing'));
        bubble?.classList.add('is-editing');
    }

    function exitEdit() {
        editingId = null;
        cancelBtn.hidden = true;
        form.classList.remove('editing');
        document.querySelectorAll('.bubble').forEach(b => b.classList.remove('is-editing'));
        input.value = '';
        input.dispatchEvent(new Event('input'));
    }

    cancelBtn?.addEventListener('click', exitEdit);
    document.addEventListener('keydown', (e) => { if (e.key === 'Escape' && editingId) exitEdit(); });

    async function modTimeout(userId) {
        const choice = await chooseTimeout();
        if (!choice) return;
        await fetch('/ForumMod/Ban', {
            method: 'POST',
            headers: { 'Content-Type': 'application/x-www-form-urlencoded' },
            body: `userId=${encodeURIComponent(userId)}&hours=${choice.hours}&permanent=false&reason=${encodeURIComponent(choice.reason)}`
        });
        toast('Наложен таймаут.');
    }

    async function modBan(userId) {
        const { root, close } = modal(`
      <h3 class="pg-modal__title">Перманентен бан</h3>
      <div class="pg-modal__body">
        <div class="pg-field"><label>Причина (по желание)</label><input class="pg-input" name="reason"></div>
      </div>
      <div class="pg-modal__footer">
        <button class="pg-btn pg-ghost" data-cancel>Отказ</button>
        <button class="pg-btn danger" data-ok>Бан</button>
      </div>
    `);
        root.querySelector('[data-cancel]').onclick = close;
        root.querySelector('[data-ok]').onclick = async () => {
            const reason = root.querySelector('input[name="reason"]').value || '';
            await fetch('/ForumMod/Ban', {
                method: 'POST',
                headers: { 'Content-Type': 'application/x-www-form-urlencoded' },
                body: `userId=${encodeURIComponent(userId)}&permanent=true&reason=${encodeURIComponent(reason)}`
            });
            close();
            toast('Потребителят е баннат.');
        };
    }

    function toast(text) {
        const t = document.createElement('div');
        t.className = 'pg-toast';
        t.textContent = text;
        document.body.appendChild(t);
        setTimeout(() => t.classList.add('in'), 10);
        setTimeout(() => { t.classList.remove('in'); setTimeout(() => t.remove(), 300); }, 2500);
    }

    // правила "кой кого може да банва"
    function canBanTarget(m) {
        if (!canModerateGlobal) return false;

        const targetOwner = !!m.authorIsOwner;
        const targetAdmin = !!m.authorIsAdmin;
        // const targetMod = !!m.authorIsForumModerator; // ако ти потрябва

        if (isOwner) {
            // Owner може всички (фронтенд; в бекенда също ще го ограничим при нужда)
            return true;
        }

        if (isAdmin) {
            // Админ не може да пипа Owner
            if (targetOwner) return false;
            return true;
        }

        if (isMod) {
            // Модератор не може да пипа Admin или Owner
            if (targetOwner || targetAdmin) return false;
            return true;
        }

        return false;
    }

    function buildMenu(bubble, m) {
        const host = bubble.querySelector('.menu');
        const btn = bubble.querySelector('.menu-btn');
        if (!btn || !host) return;

        btn.addEventListener('click', (e) => {
            e.stopPropagation();
            hideAllMenus();
            const list = document.createElement('div');
            list.className = 'list';

            if (m.canEdit) {
                const edit = document.createElement('div');
                edit.className = 'item';
                edit.textContent = '✏️  Редактирай';
                edit.onclick = () => { hideAllMenus(); enterEdit(m.id, m.rawContent, bubble); };
                list.appendChild(edit);
            }

            // Изтриване на съобщение – ако можем да модерираме
            if (canModerateGlobal) {
                const del = document.createElement('div');
                del.className = 'item danger';
                del.textContent = '🗑  Изтрий съобщение';
                del.onclick = async () => {
                    hideAllMenus();
                    if (!confirm('Изтриване на съобщението?')) return;
                    await fetch('/ForumMod/DeletePost', {
                        method: 'POST',
                        headers: { 'Content-Type': 'application/x-www-form-urlencoded' },
                        body: `id=${m.id}`
                    });
                    window.notifyDelete && window.notifyDelete(m.id);
                    await window.reloadMessages();
                };
                list.appendChild(del);
            }

            const isSelf = currentUserId && m.authorId === currentUserId;
            const canBanThis = !isSelf && canBanTarget(m);

            if (canBanThis) {
                const timeout = document.createElement('div');
                timeout.className = 'item';
                timeout.textContent = '⏳ Таймаут…';
                timeout.onclick = () => { hideAllMenus(); modTimeout(m.authorId); };
                list.appendChild(timeout);

                const ban = document.createElement('div');
                ban.className = 'item danger';
                ban.textContent = '🚫 Перманентен бан';
                ban.onclick = () => { hideAllMenus(); modBan(m.authorId); };
                list.appendChild(ban);
            }

            if (!list.childNodes.length) return;

            host.appendChild(list);
            btn.setAttribute('aria-expanded', 'true');
        });
    }

    function messageEl(m) {
        const el = tpl.content.firstElementChild.cloneNode(true);
        el.dataset.id = m.id;

        const authorEl = el.querySelector('.author');
        authorEl.textContent = m.authorDisplayName || 'Потребител';

        // ===== BADGE за BAN / TIMEOUT – виждат го само модераторите =====
        if (canModerateGlobal && m.authorIsBanned) {
            const badge = document.createElement('span');
            const isPerm = !!m.authorBanIsPermanent;

            badge.className = 'msg-ban-badge ' + (isPerm ? 'permaban' : 'timeout');
            badge.textContent = isPerm ? 'PERMABAN' : 'TIMEOUT';

            // tooltip текст
            let tooltip = isPerm ? 'Пермабан' : 'Таймаут';
            if (!isPerm && m.authorBanUntilUtc) {
                try {
                    const dt = new Date(m.authorBanUntilUtc);
                    tooltip += ' до ' + dt.toLocaleString();
                } catch { }
            }
            if (m.authorBanReason) {
                tooltip += ' – ' + m.authorBanReason;
            }
            badge.title = tooltip;

            authorEl.appendChild(badge);
        }

        const timeEl = el.querySelector('.time');
        timeEl.textContent = human(m.createdLocal);
        if (m.edited) {
            const ed = document.createElement('span');
            ed.className = 'edited';
            ed.textContent = ' (редактирано)';
            timeEl.appendChild(ed);
        }

        el.querySelector('.content').innerHTML = m.htmlContent;

        const attWrap = el.querySelector('.attachments');
        if (m.attachments?.length) {
            for (const a of m.attachments) {
                if (a.isImage) {
                    const img = document.createElement('img');
                    img.src = '/' + a.path;
                    img.alt = a.fileName;
                    attWrap.appendChild(img);
                } else {
                    const link = document.createElement('a');
                    link.href = '/' + a.path;
                    link.textContent = a.fileName;
                    link.target = '_blank';
                    attWrap.appendChild(link);
                }
            }
        }

        buildMenu(el.querySelector('.bubble'), m);
        return el;
    }

    function render(list) {
        const keep = nearBottom(listEl);
        listEl.innerHTML = '';
        for (const m of list) listEl.appendChild(messageEl(m));
        if (keep) scrollBottom(true);
    }

    window.reloadMessages = async function () { render(await fetchMessages()); };

    if (input) {
        const ar = () => {
            input.style.height = 'auto';
            input.style.height = Math.min(input.scrollHeight, 150) + 'px';
        };
        input.addEventListener('input', () => { ar(); window.typing && window.typing(); });
        ar();
    }

    if (form) {
        form.addEventListener('submit', async (e) => {
            e.preventDefault();

            if (editingId) {
                const res = await fetch('/Forum/EditMessage', {
                    method: 'POST',
                    headers: { 'Content-Type': 'application/x-www-form-urlencoded' },
                    body: `id=${encodeURIComponent(editingId)}&content=${encodeURIComponent(input.value)}`
                });
                if (res.ok) {
                    window.notifyEdit && window.notifyEdit(editingId);
                    exitEdit();
                    await window.reloadMessages();
                    scrollBottom(true);
                }
                return;
            }

            const fd = new FormData(form);
            fd.append('topicId', topicId);
            const res = await fetch('/Forum/PostMessage', { method: 'POST', body: fd, cache: 'no-store' });
            if (res.ok) {
                form.reset();
                input.style.height = '40px';
                window.notifyNewPost && window.notifyNewPost();
                await window.reloadMessages();
                scrollBottom(true);
            } else {
                const text = await res.text();
                banBanner(text || 'Неуспешно изпращане.');
            }
        });
    }

    const lockBtn = document.querySelector('[data-lock-toggle]');
    if (lockBtn) {
        lockBtn.addEventListener('click', async () => {
            const cur = lockBtn.getAttribute('data-locked') === 'true';
            const res = await fetch('/ForumMod/Lock', {
                method: 'POST',
                headers: { 'Content-Type': 'application/x-www-form-urlencoded' },
                body: `id=${encodeURIComponent(topicId)}&lockIt=${(!cur).toString()}`
            });
            if (res.ok) {
                lockBtn.setAttribute('data-locked', (!cur).toString());
                lockBtn.textContent = cur ? 'Заключи' : 'Отключи';
                toast(cur ? 'Темата е отключена.' : 'Темата е заключена.');
            }
        });
    }

    const delTopicBtn = document.querySelector('[data-delete-topic]');
    if (delTopicBtn) {
        delTopicBtn.addEventListener('click', async () => {
            const { root, close } = modal(`
        <h3 class="pg-modal__title">Изтриване на тема</h3>
        <div class="pg-modal__body">Сигурен ли си, че искаш да изтриеш темата?</div>
        <div class="pg-modal__footer">
          <button class="pg-btn pg-ghost" data-cancel>Отказ</button>
          <button class="pg-btn danger" data-ok>Изтрий</button>
        </div>`);
            root.querySelector('[data-cancel]').onclick = close;
            root.querySelector('[data-ok]').onclick = async () => {
                const res = await fetch('/ForumMod/DeleteTopic', {
                    method: 'POST',
                    headers: { 'Content-Type': 'application/x-www-form-urlencoded' },
                    body: `id=${encodeURIComponent(topicId)}`
                });
                close();
                if (res.ok) window.location.href = '/Forum';
            };
        });
    }

    function banBanner(text) {
        let b = document.getElementById('banNotice');
        if (!b) {
            b = document.createElement('div');
            b.id = 'banNotice';
            b.className = 'pg-ban';
            form.parentElement.insertBefore(b, form);
        }
        b.textContent = text;
        if (input) input.disabled = true;
        document.querySelectorAll('#composer input, #composer textarea, #composer button').forEach(el => el.disabled = true);
    }

    (async function checkStatus() {
        if (!form) return;
        const res = await fetch('/api/forum/me/status', { cache: 'no-store' });
        if (!res.ok) return;
        const s = await res.json();
        if (s.isBanned) {
            const msg = s.isPermanent
                ? 'Достъпът до писане е ограничен (перманентен бан).'
                : `Ти си в таймаут до ${new Date(s.untilUtc + 'Z').toLocaleString()}.`;
            banBanner(s.reason ? `${msg} Причина: ${s.reason}` : msg);
        }
    })();

    window.reloadMessages();
    setTimeout(scrollBottom, 150);
})();
