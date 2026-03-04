function getServerBaseUrl() {
    const params = new URLSearchParams(window.location.search);
    const port = params.get("server") || "7257"; // дефолт

    return `https://localhost:${port}`;
}

const SERVER = getServerBaseUrl();

console.log("Using SERVER:", SERVER);

function addMessage(text) {
    const list = document.getElementById("messagesList");
    if (!list) return;

    const li = document.createElement("li");
    li.textContent = text;
    list.appendChild(li);
}

function setStatus(text) {
    const el = document.getElementById("connStatus");
    if (el) el.textContent = text;
}

const onlineAgents = new Set();
const onlineCustomers = new Set();

function renderPresence() {
    const agentsEl = document.getElementById("onlineAgents");
    const customersEl = document.getElementById("onlineCustomers");

    if (agentsEl) agentsEl.textContent = [...onlineAgents].join(", ") || "(none)";
    if (customersEl) customersEl.textContent = [...onlineCustomers].join(", ") || "(none)";
}

async function login(userId, role) {
    const res = await fetch(`${SERVER}/api/auth/login`, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ userId, role })
    });

    if (!res.ok) {
        const t = await res.text();
        throw new Error("Login failed: " + t);
    }

    const data = await res.json();
    // server might return { access_token: "..." } or { accessToken: "..." }
    const tkn = data.access_token ?? data.accessToken;
    if (!tkn) throw new Error("Login ok, but token field not found in response");
    return tkn;
}

let currentUserId = "cust1";
let currentRole = "Customer";

let token = null;

let chatConnection = null;    // /hubs/support
let notifyConnection = null;  // /hubs/notifications (optional)

const joinedTickets = new Set();  
const lastSeenMessageId = {};        
let outbox = [];      

function isChatConnected() {
    return chatConnection &&
        chatConnection.state === signalR.HubConnectionState.Connected;
}

async function safeInvoke(method, ...args) {
    if (isChatConnected()) {
        return chatConnection.invoke(method, ...args);
    }
    outbox.push({ method, args });
    addMessage(`SYSTEM: queued (${method}) because offline`);
}

async function flushOutbox() {
    if (!isChatConnected()) return;

    while (outbox.length > 0) {
        const { method, args } = outbox.shift();
        try {
            await chatConnection.invoke(method, ...args);
            addMessage(`SYSTEM: sent from queue (${method})`);
        } catch (e) {
            console.error("flushOutbox failed", method, e);
            outbox.unshift({ method, args });
            break;
        }
    }
}

async function afterReconnect() {
    for (const ticketId of joinedTickets) {
        try {
            await chatConnection.invoke("JoinTicket", ticketId);
            addMessage(`SYSTEM: re-joined ticket ${ticketId}`);
        } catch (e) {
            console.error("re-join failed", ticketId, e);
        }
    }

    for (const ticketId of joinedTickets) {
        const afterId = lastSeenMessageId[ticketId] ?? 0;

        try {
            const missed = await chatConnection.invoke("GetAfter", ticketId, afterId, 200);

            if (missed && missed.length > 0) {
                addMessage(`--- MISSED (${ticketId}) count=${missed.length} ---`);
                for (const m of missed) {
                    const id = m.id ?? m.Id;
                    const from = m.from ?? m.senderUserId ?? m.From;
                    const text = m.text ?? m.mess ?? m.Text;
                    const tId = m.ticketId ?? m.TicketId ?? ticketId;

                    addMessage(`[MISSED ${tId}] ${from}: ${text} (id=${id})`);
                    if (typeof id === "number") {
                        lastSeenMessageId[tId] = Math.max(lastSeenMessageId[tId] ?? 0, id);
                        try { chatConnection.invoke("Ack", id, "Delivered"); } catch { }
                    }
                }
            }
        } catch (e) {
            console.warn("GetAfter not available or failed", e);
        }
    }
}

async function startAll() {
    try {
        setStatus("Connecting...");
        token = await login(currentUserId, currentRole);
        console.log("TOKEN OK:", token.substring(0, 10) + "...");

        await startChatHub();
        await startNotificationHub(); 

        setStatus("Connected");
        addMessage(`SYSTEM: Ready as ${currentUserId} (${currentRole})`);
    } catch (e) {
        console.error(e);
        setStatus("Disconnected");
        addMessage("SYSTEM: Startup failed (see console). Retrying in 3s...");
        setTimeout(startAll, 3000);
    }
}

async function startChatHub() {
    chatConnection = new signalR.HubConnectionBuilder()
        .withUrl(`${SERVER}/hubs/support`, {
            accessTokenFactory: () => token
        })
        .withAutomaticReconnect()
        .build();

    chatConnection.onreconnecting(err => {
        console.warn("CHAT reconnecting", err);
        setStatus("Reconnecting...");
    });

    chatConnection.onreconnected(async () => {
        console.warn("CHAT reconnected");
        setStatus("Connected");
        await afterReconnect();
        await flushOutbox();
    });

    chatConnection.onclose(err => {
        console.error("CHAT closed", err);
        setStatus("Disconnected");
    });

    chatConnection.on("Receive", (message) => addMessage(message));
    chatConnection.on("System", (message) => addMessage("SYSTEM: " + message));

    chatConnection.on("ReceiveMessage", (m) => {
        const id = m.id ?? m.Id;
        const from = m.from ?? m.senderUserId ?? m.From;
        const text = m.text ?? m.mess ?? m.Text;
        const ticketId = m.ticketId ?? m.TicketId ?? "?";
        const status = m.status ?? m.Status ?? "";

        addMessage(`[${ticketId}] ${from}: ${text} (id=${id}${status ? ", status=" + status : ""})`);

        if (typeof id === "number") {
            lastSeenMessageId[ticketId] = Math.max(lastSeenMessageId[ticketId] ?? 0, id);
            chatConnection.invoke("Ack", id, "Delivered").catch(() => { });
        }
    });

    chatConnection.on("MessageStatusChanged", (m) => {
        const id = m.id ?? m.Id;
        const status = m.status ?? m.Status;
        addMessage(`STATUS: msg ${id} -> ${status}`);
    });

    chatConnection.on("UserOnline", (userId, role) => {
        if (role === "Agent") onlineAgents.add(userId);
        else if (role === "Customer") onlineCustomers.add(userId);
        addMessage(`PRESENCE: ${userId} (${role}) ONLINE`);
        renderPresence();
    });

    chatConnection.on("UserOffline", (userId, role) => {
        if (role === "Agent") onlineAgents.delete(userId);
        else if (role === "Customer") onlineCustomers.delete(userId);
        addMessage(`PRESENCE: ${userId} (${role}) OFFLINE`);
        renderPresence();
    });

    setStatus("Connecting...");
    await chatConnection.start();
    setStatus("Connected");
    addMessage("SYSTEM: Chat hub connected");
    console.log("CHAT connected, connectionId =", chatConnection.connectionId);

    try {
        const online = await chatConnection.invoke("GetOnlineUsers");
        console.log("ONLINE USERS:", online);
    } catch {
        try {
            const online = await chatConnection.invoke("GetOnlineUser");
            console.log("ONLINE USERS:", online);
        } catch { }
    }
}

async function startNotificationHub() {
    notifyConnection = new signalR.HubConnectionBuilder()
        .withUrl(`${SERVER}/hubs/notifications`, {
            accessTokenFactory: () => token
        })
        .withAutomaticReconnect()
        .build();

    notifyConnection.on("NewTicketCreated", (data) => {
        addMessage(`NOTIFY: NewTicketCreated ticket=${data.ticketId}, customer=${data.customerId}`);
    });

    notifyConnection.on("TicketAssigned", (data) => {
        addMessage(`NOTIFY: TicketAssigned ticket=${data.ticketId}, agent=${data.agentId}`);
    });

    notifyConnection.on("TicketClosed", (data) => {
        addMessage(`NOTIFY: TicketClosed ticket=${data.ticketId}, customer=${data.customerId}`);
    });

    notifyConnection.onreconnecting(err => console.warn("NOTIFY reconnecting", err));
    notifyConnection.onreconnected(id => console.warn("NOTIFY reconnected", id));
    notifyConnection.onclose(err => console.warn("NOTIFY closed", err));

    try {
        await notifyConnection.start();
        addMessage("SYSTEM: Notifications hub connected");
        console.log("NOTIFY connected, connectionId =", notifyConnection.connectionId);
    } catch (e) {
        console.warn("Notifications hub not available (yet)", e);
        addMessage("SYSTEM: Notifications hub not connected (not implemented yet?)");
    }
}

window.joinTicket = async function () {
    try {
        const ticketId = document.getElementById("ticketInput")?.value?.trim();
        if (!ticketId) {
            addMessage("SYSTEM: ticketId is empty");
            return;
        }

        joinedTickets.add(ticketId);

        await safeInvoke("JoinTicket", ticketId);
        addMessage(`SYSTEM: JoinTicket(${ticketId}) invoked`);
    } catch (e) {
        console.error(e);
        addMessage("SYSTEM: JoinTicket failed (see console)");
    }
};

window.sendToTicket = async function () {
    try {
        const ticketId = document.getElementById("ticketInput")?.value?.trim();
        const message = document.getElementById("messageInput")?.value;

        if (!ticketId) {
            addMessage("SYSTEM: ticketId is empty");
            return;
        }
        if (!message) {
            addMessage("SYSTEM: message is empty");
            return;
        }

        if (!joinedTickets.has(ticketId)) {
            joinedTickets.add(ticketId);
            await safeInvoke("JoinTicket", ticketId);
            addMessage(`SYSTEM: auto-joined ${ticketId}`);
        }

        await safeInvoke("SendToTicket", ticketId, message);
    } catch (e) {
        console.error(e);
        addMessage("SYSTEM: SendToTicket failed (see console)");
    }
};

window.loadHistory = async function () {
    try {
        const ticketId = document.getElementById("ticketInput")?.value?.trim();
        if (!ticketId) {
            addMessage("SYSTEM: ticketId is empty");
            return;
        }

        const res = await chatConnection.invoke("GetHistory", ticketId, 1, 20);
        addMessage(`--- HISTORY ticket=${ticketId}, total=${res.total}, page=${res.page} ---`);
        (res.items || []).forEach(m => {
            addMessage(`[H] ${m.from}: ${m.text} (id=${m.id}, status=${m.status})`);
            lastSeenMessageId[ticketId] = Math.max(lastSeenMessageId[ticketId] ?? 0, m.id);
        });
    } catch (e) {
        console.error(e);
        addMessage("SYSTEM: LoadHistory failed (see console)");
    }
};

startAll();