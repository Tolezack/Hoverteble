"use strict";
const http = require("http");
const fs = require("fs");
const path = require("path");
const crypto = require("crypto");
const { WebSocketServer, WebSocket } = require("ws");

const PORT = Number(process.env.PORT || 3000);
const MAX_VIEWERS = Math.max(1, Math.min(12, Number(process.env.MAX_VIEWERS || 4)));
const PUBLIC_DIR = path.join(__dirname, "public");
const rooms = new Map();
const clients = new Map();
const MIME = {
  ".html": "text/html; charset=utf-8",
  ".css": "text/css; charset=utf-8",
  ".js": "text/javascript; charset=utf-8",
  ".json": "application/json; charset=utf-8",
  ".svg": "image/svg+xml",
  ".png": "image/png",
  ".ico": "image/x-icon"
};

function send(ws, payload) {
  if (ws && ws.readyState === WebSocket.OPEN) ws.send(JSON.stringify(payload));
}
function createRoomCode() {
  const alphabet = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ";
  let code;
  do {
    code = "";
    for (let i = 0; i < 6; i += 1) code += alphabet[crypto.randomInt(0, alphabet.length)];
  } while (rooms.has(code));
  return code;
}
function removeFromRoom(ws) {
  const code = ws.roomCode;
  if (!code) return;
  const room = rooms.get(code);
  ws.roomCode = null;
  ws.role = null;
  if (!room) return;
  if (room.host === ws) {
    for (const viewerId of room.viewers) send(clients.get(viewerId), { type: "host-ended" });
    rooms.delete(code);
    return;
  }
  if (room.viewers.delete(ws.clientId)) {
    send(room.host, { type: "viewer-left", viewerId: ws.clientId, viewerCount: room.viewers.size });
  }
  if (!room.host && room.viewers.size === 0) rooms.delete(code);
}
function handleMessage(ws, message) {
  if (!message || typeof message !== "object") return;

  if (message.action === "create-room") {
    removeFromRoom(ws);
    const code = createRoomCode();
    rooms.set(code, { host: ws, viewers: new Set() });
    ws.roomCode = code;
    ws.role = "host";
    send(ws, { type: "room-created", room: code, clientId: ws.clientId, maxViewers: MAX_VIEWERS });
    return;
  }

  if (message.action === "join-room") {
    const code = String(message.room || "").trim().toUpperCase();
    const room = rooms.get(code);
    if (!/^[A-HJ-NP-Z2-9]{6}$/.test(code) || !room || room.host.readyState !== WebSocket.OPEN) {
      send(ws, { type: "error", code: "ROOM_NOT_FOUND", message: "Essa sala não existe ou já foi encerrada." });
      return;
    }
    if (room.viewers.size >= MAX_VIEWERS) {
      send(ws, { type: "error", code: "ROOM_FULL", message: "Essa sala atingiu o limite de espectadores." });
      return;
    }
    removeFromRoom(ws);
    room.viewers.add(ws.clientId);
    ws.roomCode = code;
    ws.role = "viewer";
    send(ws, { type: "room-joined", room: code, clientId: ws.clientId, hostId: room.host.clientId });
    send(room.host, { type: "viewer-joined", viewerId: ws.clientId, viewerCount: room.viewers.size });
    return;
  }

  if (message.action === "signal") {
    const room = rooms.get(ws.roomCode);
    const targetId = String(message.to || "");
    if (!room || !message.signal || typeof message.signal !== "object") return;
    const isMember = (room.host && room.host.clientId === targetId) || room.viewers.has(targetId);
    if (!isMember || targetId === ws.clientId) return;
    send(clients.get(targetId), { type: "signal", from: ws.clientId, signal: message.signal });
    return;
  }

  if (message.action === "room-event") {
    const room = rooms.get(ws.roomCode);
    if (!room || room.host !== ws || message.event !== "stream-ended") return;
    for (const viewerId of room.viewers) send(clients.get(viewerId), { type: "room-event", event: "stream-ended" });
    return;
  }

  if (message.action === "leave-room") removeFromRoom(ws);
}

const server = http.createServer((req, res) => {
  const url = new URL(req.url, "http://localhost");
  if (url.pathname === "/health") {
    res.writeHead(200, { "Content-Type": "application/json; charset=utf-8", "Cache-Control": "no-store" });
    res.end(JSON.stringify({ ok: true, activeRooms: rooms.size }));
    return;
  }
  if (req.method !== "GET" && req.method !== "HEAD") {
    res.writeHead(405, { Allow: "GET, HEAD" });
    res.end("Method not allowed");
    return;
  }
  let relativePath;
  try {
    relativePath = decodeURIComponent(url.pathname === "/" ? "/index.html" : url.pathname);
  } catch {
    res.writeHead(400);
    res.end("Bad request");
    return;
  }
  const filePath = path.resolve(PUBLIC_DIR, "." + relativePath);
  if (!filePath.startsWith(PUBLIC_DIR + path.sep)) {
    res.writeHead(403);
    res.end("Forbidden");
    return;
  }
  fs.readFile(filePath, (error, data) => {
    if (error) {
      res.writeHead(error.code === "ENOENT" ? 404 : 500);
      res.end(error.code === "ENOENT" ? "Not found" : "Server error");
      return;
    }
    res.writeHead(200, {
      "Content-Type": MIME[path.extname(filePath)] || "application/octet-stream",
      "Cache-Control": path.extname(filePath) === ".html" ? "no-cache" : "public, max-age=3600",
      "X-Content-Type-Options": "nosniff",
      "Referrer-Policy": "no-referrer"
    });
    if (req.method === "HEAD") res.end();
    else res.end(data);
  });
});

const wss = new WebSocketServer({ server, maxPayload: 64 * 1024 });
wss.on("connection", (ws) => {
  ws.clientId = crypto.randomUUID();
  ws.roomCode = null;
  ws.role = null;
  clients.set(ws.clientId, ws);
  send(ws, { type: "connected", clientId: ws.clientId });
  ws.on("message", (raw) => {
    try {
      handleMessage(ws, JSON.parse(raw.toString()));
    } catch {
      send(ws, { type: "error", code: "BAD_MESSAGE", message: "Mensagem inválida." });
    }
  });
  ws.on("close", () => {
    removeFromRoom(ws);
    clients.delete(ws.clientId);
  });
  ws.on("error", () => {
    removeFromRoom(ws);
    clients.delete(ws.clientId);
  });
});
server.listen(PORT, "0.0.0.0", () => console.log("Hoverteble Live listening on port " + PORT));
