(function () {
    const fab = document.getElementById("aiAssistantFab");
    const panel = document.getElementById("aiAssistantPanel");
    const closeBtn = document.getElementById("aiCloseBtn");
    const sendBtn = document.getElementById("aiSendBtn");
    const input = document.getElementById("aiInput");
    const messages = document.getElementById("aiMessages");
    const quick = document.getElementById("aiQuick");

    if (!fab || !panel || !input || !messages || !quick || !closeBtn || !sendBtn) return;

    let quickLoaded = false;

    // Ако стане true -> quick въпросите повече НЕ се показват до refresh
    let quickDisabledUntilRefresh = false;

    function showQuick() {
        if (quickDisabledUntilRefresh) return;
        quick.classList.remove("d-none");
    }

    function hideQuick() {
        quick.classList.add("d-none");
    }

    function addBubble(text, cssClass) {
        const div = document.createElement("div");
        div.className = "ai-bubble " + cssClass;
        div.textContent = text;
        messages.appendChild(div);
        messages.scrollTop = messages.scrollHeight;
    }

    async function loadQuick() {
        if (quickDisabledUntilRefresh) return;

        try {
            const res = await fetch("/ai/quick", { cache: "no-store" });
            if (!res.ok) return;

            const items = await res.json();

            quick.innerHTML = "";
            items.forEach(q => {
                const chip = document.createElement("div");
                chip.className = "ai-chip";
                chip.textContent = q;

                chip.addEventListener("click", () => {
                    if (quickDisabledUntilRefresh) return;
                    input.value = q;
                    send(true);
                });

                quick.appendChild(chip);
            });

            quickLoaded = true;
            showQuick();
        } catch (e) {
        }
    }

    async function send(isQuick) {
        const text = (input.value || "").trim();
        if (!text) return;

        const quickFlag = !!isQuick;

        addBubble(text, "ai-user");
        input.value = "";

        // Ако потребителят пише свободен текст -> изключваме quick въпросите до refresh
        if (!quickFlag) {
            quickDisabledUntilRefresh = true;
            hideQuick();
        }

        const payload = {
            message: text,
            isQuick: quickFlag,
            connectorType: null,
            isDc: null,
            powerKw: null
        };

        try {
            const res = await fetch("/ai/chat", {
                method: "POST",
                headers: { "Content-Type": "application/json" },
                body: JSON.stringify(payload)
            });

            if (!res.ok) {
                addBubble("Възникна проблем при връзката с AI. Опитай пак.", "ai-bot");
                return;
            }

            const data = await res.json();
            addBubble(data.answer || "Няма отговор.", "ai-bot");
        } catch (e) {
            addBubble("Възникна проблем при връзката с AI. Опитай пак.", "ai-bot");
        }
    }

    fab.addEventListener("click", async () => {
        panel.classList.toggle("d-none");

        if (!panel.classList.contains("d-none")) {
            if (messages.childElementCount === 0) {
                addBubble("Здрасти. Мога да ти помогна с конектори, AC/DC и мощности (kW) при зареждане на електромобили.", "ai-bot");
            }

            // НЕ връщаме quick, ако вече са “изключени” от свободен текст
            if (!quickDisabledUntilRefresh) {
                if (!quickLoaded) {
                    await loadQuick();
                } else {
                    showQuick();
                }
            } else {
                hideQuick();
            }

            input.focus();
        }
    });

    closeBtn.addEventListener("click", () => {
        panel.classList.add("d-none");
    });

    sendBtn.addEventListener("click", () => send(false));

    input.addEventListener("keydown", (e) => {
        if (e.key === "Enter") {
            e.preventDefault();
            send(false);
        }
    });
})();
