// wwwroot/js/forumHub.js
(function () {
    const topicId = (window.forumTopicId ?? '').toString();

    function isConnected(h) {
        return h && h.state && h.state.toLowerCase() === 'connected';
    }

    const hub = new signalR.HubConnectionBuilder()
        .withUrl(`/hubs/forum?topicId=${encodeURIComponent(topicId)}`)
        .withAutomaticReconnect([0, 2000, 5000, 10000, 20000])
        .build();

    // server -> client
    hub.on('NewPost', () => {
        console.log('[Hub] NewPost received');
        window.reloadMessages && window.reloadMessages();
    });
    hub.on('PostEdited', (id) => {
        console.log('[Hub] PostEdited received', id);
        window.reloadMessages && window.reloadMessages();
    });
    hub.on('PostDeleted', (id) => {
        console.log('[Hub] PostDeleted received', id);
        window.reloadMessages && window.reloadMessages();
    });
    hub.on('Typing', (name) => {
        // console.log('[Hub] Typing', name);
        window.showTyping && window.showTyping(name);
    });

    async function startHub() {
        try {
            await hub.start();
            console.log('[Hub] connected:', hub.connectionId);

            // explicit join (дублираме query-то, ако е пропаднало)
            if (topicId) {
                try {
                    await hub.invoke('JoinTopic', topicId);
                    console.log('[Hub] JoinTopic ok:', topicId);
                } catch (e) {
                    console.warn('[Hub] JoinTopic failed', e);
                }
            }
        } catch (err) {
            console.error('[Hub] start failed, retrying…', err);
            setTimeout(startHub, 2000);
        }
    }
    startHub();

    async function invokeWhenConnected(method, ...args) {
        let tries = 0;
        while (!isConnected(hub) && tries < 15) {
            await new Promise(r => setTimeout(r, 200));
            tries++;
        }
        if (isConnected(hub)) {
            try { await hub.invoke(method, ...args); }
            catch (e) { console.error(`[Hub] invoke ${method} failed`, e); }
        } else {
            console.warn('[Hub] still not connected, skipping invoke', method);
        }
    }

    window.notifyNewPost = function () {
        if (!topicId) return;
        console.log('[Hub] notifyNewPost');
        invokeWhenConnected('BroadcastNewPost', topicId);
    };
    window.notifyEdit = function (id) {
        if (!topicId) return;
        console.log('[Hub] notifyEdit', id);
        invokeWhenConnected('BroadcastEdit', id, topicId);
    };
    window.notifyDelete = function (id) {
        if (!topicId) return;
        console.log('[Hub] notifyDelete', id);
        invokeWhenConnected('BroadcastDelete', id, topicId);
    };

    let typingThrottle = 0;
    window.typing = function () {
        const now = Date.now();
        if (now - typingThrottle < 1500) return;
        typingThrottle = now;
        if (!topicId) return;
        invokeWhenConnected('Typing', topicId, window.currentUserDisplayName || '');
    };
})();
