"use strict";
(() => {
  const $ = (id) => document.getElementById(id);
  const e = {
    modeGrid: $("modeGrid"), hostPanel: $("hostPanel"), viewerPanel: $("viewerPanel"),
    hostRoomCode: $("hostRoomCode"), hostStatus: $("hostStatus"), copyInvite: $("copyInvite"),
    shareButton: $("shareButton"), qualitySelect: $("qualitySelect"), viewerCount: $("viewerCount"),
    viewerList: $("viewerList"), roomCodeInput: $("roomCodeInput"), joinButton: $("joinButton"),
    viewerStatus: $("viewerStatus"), videoShell: $("videoShell"), remoteVideo: $("remoteVideo"),
    waitingCard: $("waitingCard"), viewerStats: $("viewerStats"), leaveButton: $("leaveButton"), toast: $("toast")
  };
  const profiles = {
    light: { width: 1280, height: 720, fps: 24, bitrate: 1100000 },
    balanced: { width: 1600, height: 900, fps: 30, bitrate: 1900000 },
    sharp: { width: 1920, height: 1080, fps: 30, bitrate: 3000000 }
  };
  const rtcConfig = { iceServers: [
    { urls: "stun:stun.l.google.com:19302" },
    { urls: "stun:stun1.l.google.com:19302" }
  ] };
  const state = {
    socket: null, role: null, room: null, clientId: null, hostId: null, localStream: null,
    peers: new Map(), viewers: new Set(), pendingViewers: new Set(), hostCandidates: new Map(),
    viewerPc: null, viewerCandidates: [], statsTimer: null, lastStats: null, maxViewers: 4, toastTimer: null
  };

  function showToast(message) {
    e.toast.textContent = message;
    e.toast.classList.add("visible");
    window.clearTimeout(state.toastTimer);
    state.toastTimer = window.setTimeout(() => e.toast.classList.remove("visible"), 2600);
  }
  function showPanel(role) {
    state.role = role;
    e.modeGrid.classList.add("hidden");
    e.hostPanel.classList.toggle("hidden", role !== "host");
    e.viewerPanel.classList.toggle("hidden", role !== "viewer");
  }
  function showHome() {
    e.modeGrid.classList.remove("hidden");
    e.hostPanel.classList.add("hidden");
    e.viewerPanel.classList.add("hidden");
  }
  function send(payload) {
    if (!state.socket || state.socket.readyState !== WebSocket.OPEN) throw new Error("A conexão com o servidor foi encerrada.");
    state.socket.send(JSON.stringify(payload));
  }
  function connectSocket() {
    if (state.socket && state.socket.readyState === WebSocket.OPEN) return Promise.resolve(state.socket);
    if (state.socket && state.socket.readyState === WebSocket.CONNECTING) {
      return new Promise((resolve, reject) => {
        state.socket.addEventListener("open", () => resolve(state.socket), { once: true });
        state.socket.addEventListener("error", () => reject(new Error("Não foi possível conectar ao servidor.")), { once: true });
      });
    }
    const url = new URL("/ws", window.location.href);
    url.protocol = window.location.protocol === "https:" ? "wss:" : "ws:";
    const socket = new WebSocket(url);
    state.socket = socket;
    socket.addEventListener("message", (event) => {
      let message;
      try { message = JSON.parse(event.data); } catch { return; }
      handleMessage(message).catch((error) => {
        console.error(error);
        setStatus("Ocorreu um erro ao negociar a conexão.", state.role);
      });
    });
    socket.addEventListener("close", () => {
      if (state.socket === socket) {
        state.socket = null;
        if (state.role === "host") setStatus("Conexão com o servidor perdida.", "host");
        if (state.role === "viewer") setStatus("Conexão com o servidor perdida.", "viewer");
      }
    });
    return new Promise((resolve, reject) => {
      const timeout = window.setTimeout(() => reject(new Error("Tempo esgotado ao conectar ao servidor.")), 10000);
      socket.addEventListener("open", () => { window.clearTimeout(timeout); resolve(socket); }, { once: true });
      socket.addEventListener("error", () => { window.clearTimeout(timeout); reject(new Error("Não foi possível conectar ao servidor.")); }, { once: true });
    });
  }
  function setStatus(message, role) {
    if (role === "host") e.hostStatus.textContent = message;
    else e.viewerStatus.textContent = message;
  }
  function renderViewers() {
    e.viewerCount.textContent = state.viewers.size + " / " + state.maxViewers;
    e.viewerList.replaceChildren();
    if (state.viewers.size === 0) {
      const empty = document.createElement("span");
      empty.className = "muted";
      empty.textContent = "Ninguém entrou ainda. Compartilhe o convite para começar.";
      e.viewerList.appendChild(empty);
      return;
    }
    let index = 1;
    state.viewers.forEach(() => {
      const chip = document.createElement("span");
      chip.className = "viewer-chip";
      chip.textContent = "Espectador " + index++;
      e.viewerList.appendChild(chip);
    });
  }

  async function createHostRoom() {
    showPanel("host");
    e.hostStatus.textContent = "Conectando ao servidor...";
    try { await connectSocket(); send({ action: "create-room" }); }
    catch (error) { setStatus(error.message, "host"); }
  }
  async function joinRoom() {
    const code = e.roomCodeInput.value.trim().toUpperCase();
    if (!/^[A-HJ-NP-Z2-9]{6}$/.test(code)) {
      setStatus("Digite um código válido de 6 caracteres.", "viewer");
      return;
    }
    e.joinButton.disabled = true;
    setStatus("Conectando à sala...", "viewer");
    try { await connectSocket(); send({ action: "join-room", room: code }); }
    catch (error) { setStatus(error.message, "viewer"); e.joinButton.disabled = false; }
  }

  async function startSharing() {
    if (!navigator.mediaDevices || !navigator.mediaDevices.getDisplayMedia) {
      setStatus("O compartilhamento exige HTTPS ou localhost e um navegador compatível.", "host");
      return;
    }
    const profile = profiles[e.qualitySelect.value] || profiles.light;
    e.shareButton.disabled = true;
    e.shareButton.querySelector("span").textContent = "Aguardando sua escolha...";
    try {
      const stream = await navigator.mediaDevices.getDisplayMedia({
        video: {
          width: { ideal: profile.width, max: profile.width }, height: { ideal: profile.height, max: profile.height },
          frameRate: { ideal: profile.fps, max: profile.fps }
        },
        audio: false
      });
      state.localStream = stream;
      e.qualitySelect.disabled = true;
      const track = stream.getVideoTracks()[0];
      if (track) track.addEventListener("ended", () => stopSharing(false), { once: true });
      e.shareButton.querySelector("span").textContent = "Parar compartilhamento";
      e.shareButton.disabled = false;
      setStatus("Sua tela está sendo compartilhada. Envie o convite para quem vai assistir.", "host");
      const waiting = Array.from(state.pendingViewers);
      state.pendingViewers.clear();
      for (const viewerId of waiting) await createHostPeer(viewerId);
    } catch (error) {
      e.shareButton.querySelector("span").textContent = "Compartilhar tela";
      e.shareButton.disabled = false;
      setStatus(error.name === "NotAllowedError" ? "Compartilhamento cancelado ou permissão negada." : "Não foi possível compartilhar a tela: " + error.message, "host");
    }
  }

  async function configureSender(sender) {
    const profile = profiles[e.qualitySelect.value] || profiles.light;
    try {
      const parameters = sender.getParameters();
      if (parameters.encodings && parameters.encodings.length > 0) {
        parameters.encodings[0].maxBitrate = profile.bitrate;
        parameters.encodings[0].maxFramerate = profile.fps;
      }
      parameters.degradationPreference = "maintain-framerate";
      await sender.setParameters(parameters);
    } catch (error) {
      console.warn("Não foi possível aplicar todos os limites de codificação:", error);
    }
  }

  async function createHostPeer(viewerId) {
    if (!state.localStream) { state.pendingViewers.add(viewerId); return; }
    if (state.peers.has(viewerId)) return;
    const pc = new RTCPeerConnection(rtcConfig);
    state.peers.set(viewerId, pc);
    state.hostCandidates.set(viewerId, []);
    pc.onicecandidate = (event) => {
      if (event.candidate) {
        try { send({ action: "signal", to: viewerId, signal: { type: "candidate", candidate: event.candidate } }); } catch {}
      }
    };
    pc.onconnectionstatechange = () => {
      if (pc.connectionState === "failed") setStatus("Um espectador perdeu a conexão. Ele pode tentar entrar novamente.", "host");
    };
    const track = state.localStream.getVideoTracks()[0];
    if (!track) return;
    await configureSender(pc.addTrack(track, state.localStream));
    const offer = await pc.createOffer();
    await pc.setLocalDescription(offer);
    send({ action: "signal", to: viewerId, signal: { type: "offer", sdp: pc.localDescription.sdp } });
  }
  async function flushHostCandidates(viewerId, pc) {
    const candidates = state.hostCandidates.get(viewerId) || [];
    state.hostCandidates.set(viewerId, []);
    for (const candidate of candidates) {
      try { await pc.addIceCandidate(candidate); } catch (error) { console.warn("Candidato ICE ignorado:", error); }
    }
  }
  async function handleHostSignal(message) {
    const pc = state.peers.get(message.from);
    if (!pc) return;
    if (message.signal.type === "answer") {
      await pc.setRemoteDescription({ type: "answer", sdp: message.signal.sdp });
      await flushHostCandidates(message.from, pc);
    } else if (message.signal.type === "candidate" && message.signal.candidate) {
      if (!pc.remoteDescription) {
        const queue = state.hostCandidates.get(message.from) || [];
        queue.push(message.signal.candidate);
        state.hostCandidates.set(message.from, queue);
      } else {
        try { await pc.addIceCandidate(message.signal.candidate); } catch (error) { console.warn("Candidato ICE ignorado:", error); }
      }
    }
  }

  function createViewerPeer() {
    if (state.viewerPc && state.viewerPc.connectionState !== "closed") return state.viewerPc;
    const pc = new RTCPeerConnection(rtcConfig);
    state.viewerPc = pc;
    pc.onicecandidate = (event) => {
      if (event.candidate) {
        try { send({ action: "signal", to: state.hostId, signal: { type: "candidate", candidate: event.candidate } }); } catch {}
      }
    };
    pc.ontrack = (event) => {
      const stream = event.streams[0] || new MediaStream([event.track]);
      e.remoteVideo.srcObject = stream;
      e.videoShell.classList.remove("hidden");
      e.waitingCard.classList.add("hidden");
      e.leaveButton.classList.remove("hidden");
      e.remoteVideo.play().catch(() => setStatus("Toque em reproduzir para iniciar o vídeo.", "viewer"));
      startStats();
    };
    pc.onconnectionstatechange = () => {
      if (pc.connectionState === "connected") setStatus("Conectado. Você está assistindo à tela do host.", "viewer");
      else if (pc.connectionState === "failed") setStatus("A conexão direta falhou. A rede pode precisar de um servidor TURN.", "viewer");
      else if (pc.connectionState === "disconnected") setStatus("Conexão instável. Tentando recuperar...", "viewer");
    };
    return pc;
  }
  async function flushViewerCandidates(pc) {
    const candidates = state.viewerCandidates;
    state.viewerCandidates = [];
    for (const candidate of candidates) {
      try { await pc.addIceCandidate(candidate); } catch (error) { console.warn("Candidato ICE ignorado:", error); }
    }
  }
  async function handleViewerSignal(message) {
    const signal = message.signal;
    if (signal.type === "offer") {
      const pc = createViewerPeer();
      await pc.setRemoteDescription({ type: "offer", sdp: signal.sdp });
      await flushViewerCandidates(pc);
      const answer = await pc.createAnswer();
      await pc.setLocalDescription(answer);
      send({ action: "signal", to: message.from, signal: { type: "answer", sdp: pc.localDescription.sdp } });
      setStatus("Negociando vídeo com o host...", "viewer");
    } else if (signal.type === "candidate" && signal.candidate) {
      const pc = state.viewerPc;
      if (!pc || !pc.remoteDescription) state.viewerCandidates.push(signal.candidate);
      else {
        try { await pc.addIceCandidate(signal.candidate); } catch (error) { console.warn("Candidato ICE ignorado:", error); }
      }
    }
  }

  function startStats() {
    stopStats();
    state.lastStats = null;
    state.statsTimer = window.setInterval(readStats, 3000);
  }
  function stopStats() {
    if (state.statsTimer) window.clearInterval(state.statsTimer);
    state.statsTimer = null;
    state.lastStats = null;
  }
  async function readStats() {
    const pc = state.viewerPc;
    if (!pc || pc.connectionState === "closed") return;
    try {
      const reports = await pc.getStats();
      let video = null;
      reports.forEach((report) => {
        if (report.type === "inbound-rtp" && (report.kind === "video" || report.mediaType === "video")) video = report;
      });
      if (!video) return;
      const now = video.timestamp;
      let bitrate = "";
      if (state.lastStats && video.bytesReceived >= state.lastStats.bytes) {
        const elapsed = now - state.lastStats.timestamp;
        if (elapsed > 0) bitrate = " · " + Math.round(((video.bytesReceived - state.lastStats.bytes) * 8) / elapsed) + " kb/s";
      }
      state.lastStats = { bytes: video.bytesReceived, timestamp: now };
      const width = video.frameWidth || 0;
      const height = video.frameHeight || 0;
      const fps = video.framesPerSecond ? Math.round(video.framesPerSecond) + " FPS" : "";
      e.viewerStats.textContent = (width && height ? width + "×" + height : "vídeo") + (fps ? " · " + fps : "") + bitrate;
    } catch {}
  }

  async function stopSharing(stopTracks) {
    const stream = state.localStream;
    if (!stream) return;
    state.localStream = null;
    e.qualitySelect.disabled = false;
    if (stopTracks) stream.getTracks().forEach((track) => track.stop());
    state.peers.forEach((pc) => pc.close());
    state.peers.clear();
    state.hostCandidates.clear();
    state.viewers.forEach((viewerId) => state.pendingViewers.add(viewerId));
    try { send({ action: "room-event", event: "stream-ended" }); } catch {}
    e.shareButton.querySelector("span").textContent = "Compartilhar tela";
    e.shareButton.disabled = false;
    setStatus("Compartilhamento parado. Você pode iniciar novamente.", "host");
  }
  function clearViewerVideo() {
    stopStats();
    if (state.viewerPc) state.viewerPc.close();
    state.viewerPc = null;
    state.viewerCandidates = [];
    e.remoteVideo.pause();
    e.remoteVideo.srcObject = null;
    e.videoShell.classList.add("hidden");
    e.waitingCard.classList.remove("hidden");
    e.viewerStats.textContent = "Aguardando transmissão...";
  }
  function closeSocket() {
    if (!state.socket) return;
    const socket = state.socket;
    state.socket = null;
    if (socket.readyState === WebSocket.OPEN) socket.send(JSON.stringify({ action: "leave-room" }));
    socket.close();
  }
  function resetHost() {
    if (state.localStream) {
      const stream = state.localStream;
      state.localStream = null;
      stream.getTracks().forEach((track) => track.stop());
    }
    state.peers.forEach((pc) => pc.close());
    state.peers.clear();
    state.viewers.clear();
    state.pendingViewers.clear();
    state.hostCandidates.clear();
    closeSocket();
    state.room = null;
    e.hostRoomCode.textContent = "------";
    e.hostStatus.textContent = "Sala encerrada.";
    e.shareButton.disabled = true;
    e.qualitySelect.disabled = false;
    e.shareButton.querySelector("span").textContent = "Compartilhar tela";
    e.copyInvite.disabled = true;
    renderViewers();
  }
  function resetViewer() {
    clearViewerVideo();
    closeSocket();
    state.room = null;
    state.hostId = null;
    state.clientId = null;
    e.joinButton.disabled = false;
    e.leaveButton.classList.add("hidden");
    e.viewerStatus.textContent = "Digite o código enviado pelo host.";
  }

  async function handleMessage(message) {
    if (message.type === "connected") { state.clientId = message.clientId; return; }
    if (message.type === "room-created") {
      state.room = message.room;
      state.clientId = message.clientId;
      state.maxViewers = message.maxViewers || 4;
      e.hostRoomCode.textContent = message.room;
      e.hostStatus.textContent = "Sala criada. Copie o convite e compartilhe com seus espectadores.";
      e.shareButton.disabled = false;
      e.copyInvite.disabled = false;
      renderViewers();
      return;
    }
    if (message.type === "room-joined") {
      state.room = message.room;
      state.clientId = message.clientId;
      state.hostId = message.hostId;
      e.joinButton.disabled = true;
      e.leaveButton.classList.remove("hidden");
      setStatus("Você entrou na sala. Aguardando o host compartilhar a tela...", "viewer");
      return;
    }
    if (message.type === "viewer-joined" && state.role === "host") {
      state.viewers.add(message.viewerId);
      if (state.localStream) await createHostPeer(message.viewerId);
      else state.pendingViewers.add(message.viewerId);
      renderViewers();
      return;
    }
    if (message.type === "viewer-left" && state.role === "host") {
      state.viewers.delete(message.viewerId);
      state.pendingViewers.delete(message.viewerId);
      const pc = state.peers.get(message.viewerId);
      if (pc) pc.close();
      state.peers.delete(message.viewerId);
      state.hostCandidates.delete(message.viewerId);
      renderViewers();
      return;
    }
    if (message.type === "signal") {
      if (state.role === "host") await handleHostSignal(message);
      else if (state.role === "viewer") await handleViewerSignal(message);
      return;
    }
    if (message.type === "room-event" && message.event === "stream-ended") {
      clearViewerVideo();
      setStatus("O host parou o compartilhamento. Aguarde a próxima transmissão.", "viewer");
      return;
    }
    if (message.type === "host-ended") {
      clearViewerVideo();
      closeSocket();
      state.room = null;
      state.hostId = null;
      e.joinButton.disabled = false;
      e.leaveButton.classList.add("hidden");
      setStatus("O host encerrou a sala.", "viewer");
      return;
    }
    if (message.type === "error") {
      setStatus(message.message || "Não foi possível completar a ação.", state.role);
      if (state.role === "viewer") e.joinButton.disabled = false;
    }
  }

  async function copyInvite() {
    if (!state.room) return;
    const invite = new URL("/", window.location.origin);
    invite.searchParams.set("room", state.room);
    try {
      await navigator.clipboard.writeText(invite.toString());
      showToast("Link de convite copiado.");
    } catch {
      showToast("Não foi possível copiar. Código: " + state.room);
    }
  }

  $("chooseHost").addEventListener("click", createHostRoom);
  $("chooseViewer").addEventListener("click", () => {
    showPanel("viewer");
    const room = new URLSearchParams(window.location.search).get("room");
    if (room) e.roomCodeInput.value = room.toUpperCase();
  });
  $("hostBack").addEventListener("click", () => { resetHost(); showHome(); });
  $("viewerBack").addEventListener("click", () => { resetViewer(); showHome(); });
  e.shareButton.addEventListener("click", async () => {
    if (state.localStream) await stopSharing(true);
    else await startSharing();
  });
  $("endRoomButton").addEventListener("click", () => { resetHost(); showHome(); showToast("Sala encerrada."); });
  e.copyInvite.addEventListener("click", copyInvite);
  e.joinButton.addEventListener("click", joinRoom);
  e.roomCodeInput.addEventListener("input", () => {
    e.roomCodeInput.value = e.roomCodeInput.value.toUpperCase().replace(/[^A-HJ-NP-Z2-9]/g, "").slice(0, 6);
  });
  e.roomCodeInput.addEventListener("keydown", (event) => { if (event.key === "Enter") joinRoom(); });
  e.leaveButton.addEventListener("click", () => { resetViewer(); showHome(); });

  const queryRoom = new URLSearchParams(window.location.search).get("room");
  if (queryRoom) {
    showPanel("viewer");
    e.roomCodeInput.value = queryRoom.toUpperCase().replace(/[^A-HJ-NP-Z2-9]/g, "").slice(0, 6);
  }
})();
