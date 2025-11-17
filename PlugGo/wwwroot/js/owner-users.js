(function () {
    const token = document.querySelector('input[name="__RequestVerificationToken"]')?.value || '';

    function post(url, data) {
        const form = new URLSearchParams();
        Object.keys(data || {}).forEach(k => form.append(k, data[k]));
        return fetch(url, {
            method: 'POST',
            headers: {
                'Content-Type': 'application/x-www-form-urlencoded; charset=UTF-8',
                'RequestVerificationToken': token
            },
            body: form.toString(),
            credentials: 'same-origin'
        }).then(r => r.json());
    }

    function toast(msg, ok) {
        const el = document.createElement('div');
        el.className = 'owner-toast ' + (ok ? 'ok' : 'err');

        const icon = document.createElement('span');
        icon.className = 'owner-toast-icon';

        if (ok) {
            icon.innerHTML = '<i class="bi bi-check-circle-fill"></i>';
        } else {
            icon.innerHTML = '<i class="bi bi-exclamation-triangle-fill"></i>';
        }

        const text = document.createElement('span');
        text.textContent = msg;

        el.appendChild(icon);
        el.appendChild(text);

        document.body.appendChild(el);
        requestAnimationFrame(() => el.classList.add('show'));

        setTimeout(() => {
            el.classList.remove('show');
            setTimeout(() => el.remove(), 220);
        }, 2400);
    }

    function setLoading(addBtn, removeBtn, isLoading) {
        const buttons = [addBtn, removeBtn].filter(Boolean);
        buttons.forEach(btn => {
            if (isLoading) {
                btn.dataset.originalHtml = btn.dataset.originalHtml || btn.innerHTML;
                btn.classList.add('owner-btn-loading');
                btn.innerHTML = '<span class="spinner-border spinner-border-sm me-1" role="status" aria-hidden="true"></span>' +
                    (btn.dataset.loadingText || btn.textContent.trim());
            } else {
                btn.classList.remove('owner-btn-loading');
                if (btn.dataset.originalHtml) {
                    btn.innerHTML = btn.dataset.originalHtml;
                }
            }
        });
    }

    document.querySelectorAll('.owner-table tr[data-user-id]').forEach(row => {
        const userId = row.getAttribute('data-user-id');
        const select = row.querySelector('.role-select');
        const addBtn = row.querySelector('.btn-add-role');
        const remBtn = row.querySelector('.btn-remove-role');
        const rolesBox = row.querySelector('.roles');

        // при твоя ред няма бутони – просто излизаме
        if (!select || !addBtn || !remBtn) {
            return;
        }

        addBtn.dataset.loadingText = 'Добавяне...';
        remBtn.dataset.loadingText = 'Премахване...';

        addBtn.addEventListener('click', async (e) => {
            e.preventDefault();
            const role = (select.value || '').trim();
            if (!role) {
                toast('Моля, избери роля от списъка.', false);
                return;
            }

            setLoading(addBtn, remBtn, true);
            const res = await post('/Owner/AddRole', { userId, role });
            setLoading(addBtn, remBtn, false);

            if (res.ok) {
                // да не дублираме badge
                let exists = false;
                rolesBox.querySelectorAll('.badge').forEach(b => {
                    if (b.textContent === role) exists = true;
                });
                if (!exists) {
                    const badge = document.createElement('span');
                    badge.className = 'badge owner-role-badge role-other me-1';
                    badge.textContent = role;
                    rolesBox.appendChild(badge);
                }
                toast('Ролята е добавена успешно.', true);
            } else {
                const err = (res.errors && res.errors[0]) || 'Грешка при добавяне на роля.';
                toast(err, false);
            }
        });

        remBtn.addEventListener('click', async (e) => {
            e.preventDefault();
            const role = (select.value || '').trim();
            if (!role) {
                toast('Моля, избери роля, която да премахнеш.', false);
                return;
            }

            setLoading(addBtn, remBtn, true);
            const res = await post('/Owner/RemoveRole', { userId, role });
            setLoading(addBtn, remBtn, false);

            if (res.ok) {
                let removed = false;
                rolesBox.querySelectorAll('.badge').forEach(b => {
                    if (b.textContent === role) {
                        b.remove();
                        removed = true;
                    }
                });

                if (removed) {
                    toast('Ролята е премахната успешно.', true);
                } else {
                    toast('Потребителят вече няма тази роля.', false);
                }
            } else {
                const err = (res.errors && res.errors[0]) || 'Грешка при премахване на роля.';
                toast(err, false);
            }
        });
    });
})();
