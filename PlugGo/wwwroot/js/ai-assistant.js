(function () {
    const fab = document.getElementById("aiAssistantFab");
    const panel = document.getElementById("aiAssistantPanel");
    const closeBtn = document.getElementById("aiCloseBtn");
    const sendBtn = document.getElementById("aiSendBtn");
    const input = document.getElementById("aiInput");
    const messages = document.getElementById("aiMessages");
    const quick = document.getElementById("aiQuick");

    if (!fab || !panel) return;

    function addBubble(text, cssClass) {
        const div = document.createElement("div");
        div.className = "ai-bubble " + cssClass;
        div.textContent = text;
        messages.appendChild(div);
        messages.scrollTop = messages.scrollHeight;
    }

    async function loadQuick() {
        const res = await fetch("/ai/quick");
        const items = await res.json();

        quick.innerHTML = "";
        items.forEach(q => {
            const chip = document.createElement("div");
            chip.className = "ai-chip";
            chip.textContent = q;
            chip.addEventListener("click", () => {
                input.value = q;
                send();
            });
            quick.appendChild(chip);
        });
    }

    async function send() {
        const text = (input.value || "").trim();
        if (!text) return;

        addBubble(text, "ai-user");
        input.value = "";

        const payload = {
            message: text,
            connectorType: null,
            isDc: null,
            powerKw: null
        };

        const res = await fetch("/ai/chat", {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify(payload)
        });

        const data = await res.json();
        addBubble(data.answer || "Няма отговор.", "ai-bot");
    }

    fab.addEventListener("click", async () => {
        panel.classList.toggle("d-none");
        if (!panel.classList.contains("d-none")) {
            if (messages.childElementCount === 0) {
                addBubble("Здрасти. Мога да ти помогна с конектори, AC/DC, мощности и избор на станция.", "ai-bot");
            }
            await loadQuick();
            input.focus();
        }
    });

    closeBtn.addEventListener("click", () => {
        panel.classList.add("d-none");
    });

    sendBtn.addEventListener("click", send);

    input.addEventListener("keydown", (e) => {
        if (e.key === "Enter") {
            e.preventDefault();
            send();
        }
    });
})();
