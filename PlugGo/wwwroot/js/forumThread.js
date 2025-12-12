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

    // файлове за текущото съобщение
    const fileInput = document.getElementById('fileInput');
    const filePreview = document.getElementById('filePreview');
    let pendingFiles = []; // масив от File – без дублиране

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
        setTimeout(() => {
            t.classList.remove('in');
            setTimeout(() => t.remove(), 300);
        }, 2500);
    }

    // правила "кой кого може да банва"
    function canBanTarget(m) {
        if (!canModerateGlobal) return false;

        const targetOwner = !!m.authorIsOwner;
        const targetAdmin = !!m.authorIsAdmin;

        if (isOwner) {
            return true;
        }

        if (isAdmin) {
            if (targetOwner) return false;
            return true;
        }

        if (isMod) {
            if (targetOwner || targetAdmin) return false;
            return true;
        }

        return false;
    }

    function buildMenu(bubble, m) {
        const host = bubble.querySelector('.menu');
        const btn = bubble.querySelector('.menu-btn');
        if (!btn || !host) return;

        const isSelf = currentUserId && m.authorId === currentUserId;
        const canBanThis = !isSelf && canBanTarget(m);

        // ✅ ВАЖНО: менюто да съществува само ако има реални действия
        const hasAnyAction = !!m.canEdit || canModerateGlobal || canBanThis;
        if (!hasAnyAction) {
            host.remove();
            return;
        }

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

            // триене/мод опции — само ако има мод права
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

            // ако няма нищо — не показвай бутона
            if (!list.childNodes.length) {
                host.remove();
                return;
            }

            host.appendChild(list);
            btn.setAttribute('aria-expanded', 'true');
        });
    }

    function messageEl(m) {
        const el = tpl.content.firstElementChild.cloneNode(true);
        el.dataset.id = m.id;

        // ===== AVATAR =====
        const avatarImg = el.querySelector('.avatar-img');
        const avatarFallback = el.querySelector('.avatar-fallback');

        if (avatarImg && m.authorId) {
            avatarImg.src = `/UserProfiles/ProfilePhoto?userId=${encodeURIComponent(m.authorId)}&t=${Date.now()}`;
            avatarImg.onload = () => {
                avatarFallback && (avatarFallback.style.display = 'none');
            };
            avatarImg.onerror = () => {
                avatarImg.remove();
                // fallback остава видим 👤
            };
        }

        // ===== AUTHOR =====
        const authorEl = el.querySelector('.author');
        authorEl.textContent = m.authorDisplayName || 'Потребител';

        // ===== BADGE за BAN / TIMEOUT – виждат го само модераторите =====
        if (canModerateGlobal && m.authorIsBanned) {
            const badge = document.createElement('span');
            const isPerm = !!m.authorBanIsPermanent;

            badge.className = 'msg-ban-badge ' + (isPerm ? 'permaban' : 'timeout');
            badge.textContent = isPerm ? 'PERMABAN' : 'TIMEOUT';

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
                const url = `/api/forum/attachment/${a.id}`;

                if (a.isImage) {
                    const img = document.createElement('img');
                    img.src = url;
                    img.alt = a.fileName;
                    attWrap.appendChild(img);
                } else {
                    const link = document.createElement('a');
                    link.href = url;
                    link.textContent = a.fileName;
                    link.target = '_blank';
                    attWrap.appendChild(link);
                }
            }
        }

        // ✅ 3 точки само ако: (моето съобщение => m.canEdit) ИЛИ (имам мод-права)
        const menuWrap = el.querySelector('.menu');
        const shouldShowDots = !!m.canEdit || canModerateGlobal;

        if (!shouldShowDots) {
            menuWrap && menuWrap.remove();
        } else {
            buildMenu(el.querySelector('.bubble'), m);
        }

        return el;
    }

    function render(list) {
        const keep = nearBottom(listEl);
        listEl.innerHTML = '';
        for (const m of list) listEl.appendChild(messageEl(m));
        if (keep) scrollBottom(true);
    }

    window.reloadMessages = async function () { render(await fetchMessages()); };

    // ====== attachments handling (UI + без дублиране) ======
    function syncInputFiles() {
        if (!fileInput) return;
        const dt = new DataTransfer();
        pendingFiles.forEach(f => dt.items.add(f));
        fileInput.files = dt.files;
    }

    function renderFilePreview() {
        if (!filePreview) return;
        filePreview.innerHTML = '';

        if (!pendingFiles.length) {
            filePreview.classList.add('is-empty');
            return;
        }

        filePreview.classList.remove('is-empty');

        pendingFiles.forEach((file, index) => {
            const pill = document.createElement('div');
            pill.className = 'file-pill';

            const isImage = file.type.startsWith('image/');

            if (isImage) {
                const thumbWrap = document.createElement('div');
                thumbWrap.className = 'file-pill-thumb';
                const img = document.createElement('img');
                thumbWrap.appendChild(img);
                pill.appendChild(thumbWrap);

                const reader = new FileReader();
                reader.onload = e => { img.src = e.target.result; };
                reader.readAsDataURL(file);
            }

            const nameSpan = document.createElement('span');
            nameSpan.className = 'file-pill-name';
            nameSpan.textContent = file.name;
            pill.appendChild(nameSpan);

            const btn = document.createElement('button');
            btn.type = 'button';
            btn.className = 'file-pill-remove';
            btn.textContent = '✕';
            btn.title = 'Премахни';
            btn.onclick = () => {
                pendingFiles.splice(index, 1);
                syncInputFiles();
                renderFilePreview();
            };
            pill.appendChild(btn);

            filePreview.appendChild(pill);
        });
    }

    if (fileInput) {
        fileInput.addEventListener('change', () => {
            if (!fileInput.files) return;
            const selected = Array.from(fileInput.files);

            for (const f of selected) {
                if (!f.type.startsWith('image/')) {
                    toast(`Файлът "${f.name}" не е поддържан тип (само изображения).`);
                    continue;
                }
                const exists = pendingFiles.some(p =>
                    p.name === f.name &&
                    p.size === f.size &&
                    p.lastModified === f.lastModified
                );
                if (!exists) {
                    pendingFiles.push(f);
                }
            }

            syncInputFiles();
            renderFilePreview();
        });
    }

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

            const hasText = !!(input && input.value.trim().length);
            const hasFiles = !!(fileInput && fileInput.files && fileInput.files.length);
            if (!hasText && !hasFiles) {
                return;
            }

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
                } else {
                    toast('Редакцията не беше запазена. Опитай отново.');
                }
                return;
            }

            const fd = new FormData(form);
            fd.append('topicId', topicId);

            const res = await fetch('/Forum/PostMessage', { method: 'POST', body: fd, cache: 'no-store' });
            if (res.ok) {
                form.reset();
                pendingFiles = [];
                syncInputFiles();
                renderFilePreview();

                if (input) {
                    input.style.height = '40px';
                    input.dispatchEvent(new Event('input'));
                }

                window.notifyNewPost && window.notifyNewPost();
                await window.reloadMessages();
                scrollBottom(true);
            } else {
                if (res.status === 403) {
                    banBanner('Нямаш право да пишеш в момента.');
                } else {
                    toast('Съобщението не беше изпратено. Провери файловете и опитай пак.');
                }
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
            } else {
                toast('Неуспешна промяна на състоянието на темата.');
            }
        });
    }

    const delTopicBtn = document.querySelector('[data-delete-topic]');
    if (delTopicBtn) {
        delTopicBtn.addEventListener('click', async (ev) => {
            ev.preventDefault();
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
                else toast('Темата не беше изтрита.');
            };
        });
    }

    function banBanner(text) {
        if (!form) {
            alert(text);
            return;
        }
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
