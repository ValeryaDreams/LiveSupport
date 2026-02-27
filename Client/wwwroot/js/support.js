function addMessage(text) {
    const li = document.createElement("li");
    li.textContent = text;
    document.getElementById("messagesList").appendChild(li);
}

async function login(userId, role) {
    const res = await fetch("https://localhost:7257/api/auth/login", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ userId, role })
    });

    if (!res.ok) {
        const t = await res.text();
        throw new Error("Login failed: " + t);
    }

    const data = await res.json();
    return data.access_token;
}

let connection; // будет создан после логина

async function startConnection() {
    try {
        // token получаем внутри async функции
        const token = await login("cust1", "Customer");

        // connection создаём после того, как есть token
        connection = new signalR.HubConnectionBuilder()
            .withUrl("https://localhost:7257/hubs/support", {
                accessTokenFactory: () => token
            })
            .build();

        connection.on("Receive", (message) => addMessage(message));
        connection.on("System", (message) => addMessage("SYSTEM: " + message));
        connection.onclose(err => console.error("CLOSED", err));

        await connection.start();
        addMessage("SYSTEM: Connected");
    } catch (err) {
        console.error(err);
        addMessage("SYSTEM: Connect failed (see console)");
        setTimeout(startConnection, 3000);
    }
}

startConnection();

// чтобы работали onclick из HTML:
window.joinTicket = async function () {
    try {
        const ticketId = document.getElementById("ticketInput").value.trim();
        await connection.invoke("JoinTicket", ticketId);
    } catch (e) {
        console.error(e);
    }
};

window.sendToTicket = async function () {
    try {
        const ticketId = document.getElementById("ticketInput").value.trim();
        const message = document.getElementById("messageInput").value;
        await connection.invoke("SendToTicket", ticketId, message);
    } catch (e) {
        console.error(e);
    }
};