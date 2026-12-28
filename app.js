"use strict";
(() => {
  const $ = (id) => document.getElementById(id);
  const ui = {
    modeGrid: $("modeGrid"), hostPanel: $("hostPanel"), viewerPanel: $("viewerPanel"),
    hostRoomCode: $("hostRoomCode"), hostStatus: $("hostStatus"), copyInvite: $("copyInvite"),
    shareButton: $("shareButton"), qualitySelect: $("qualitySelect"), viewerCount: $("viewerCount"),
    viewerList: $("viewerList"), roomCodeInput: $("roomCodeInput"), joinButton: $("joinButton"),
    viewerStatus: $("viewerStatus"), videoShell: $("videoShell"), remoteVideo: $("remoteVideo"),
    waitingCard: $("waitingCard"), viewerStats: $("viewerStats"), leaveButton: $("leaveButton"),
    toast: $("toast")
  };

  const MAX_VIEWERS = 4;
  const PROFILES = {
    light: { width: 1280, height: 720, fps: 24 },
    balanced: { width: 1600, height: 900, fps: 30 },
    sharp: { width: 1920, height: 1080, fps: 30 }
  };
  const PEER_OPTIONS = {
    host: "0.peerjs.com",
    port: 443,
    path: "/",
    secure: true,
    debug: 1,
    config: {
      iceServers: [{ urls: "stun:stun.l.google.com:19302" }],
      sdpSemantics: "unified-plan"
    }
  };

  const state = {
    role: null,
    peer: null,
    room: null,
    localStream: null,
    viewers: new Map(),
    viewerConnection: null,
    viewerCall: null,
    toastTimer: null
  };

  function showToast(message) {
    ui.toast.textContent = message;
    ui.toast.classList.add("visible");
    window.clearTimeout(state.toastTimer);
    state.toastTimer = window.setTimeout(() => ui.toast.classList.remove("visible"), 2600);
  }

  function setStatus(message, role = state.role) {
    if (role === "host") ui.hostStatus.textContent = message;
    else ui.viewerStatus.textContent = message;
  }

  function showPanel(role) {
    state.role = role;
    ui.modeGrid.classList.add("hidden");
    ui.hostPanel.classList.toggle("hidden", role !== "host");
    ui.viewerPanel.classList.toggle("hidden", role !== "viewer");
  }

  function showHome() {
    ui.modeGrid.classList.remove("hidden");
    ui.hostPanel.classList.add("hidden");
    ui.viewerPanel.classList.add("hidden");
  }

  function generateRoomCode() {
    const alphabet = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ";
    const random = new Uint8Array(6);
    crypto.getRandomValues(random);
    return Array.from(random, value => alphabet[value % alphabet.length]).join("");
  }

  function peerErrorMessage(error) {
    switch (error && error.type) {
      case "peer-unavailable": return "Sala não encontrada. Confira o código e tente novamente.";
      case "unavailable-id": return "Esse código já está em uso. Gerando outro...";
      case "network": return "Não foi possível alcançar o servidor de sinalização. Verifique sua conexão.";
      case "browser-incompatible": return "Seu navegador não oferece suporte ao WebRTC necessário.";
      case "ssl-unavailable": return "Não foi possível abrir uma conexão segura com o servidor PeerJS.";
      default: return (error && error.message) || "Não foi possível conectar. Tente novamente.";
    }
  }

  function makePeer(id) {
    if (!window.Peer) throw new Error("A biblioteca PeerJS não carregou. Atualize a página e tente novamente.");
    return new window.Peer(id, PEER_OPTIONS);
  }

  function renderViewers() {
    ui.viewerCount.textContent = state.viewers.size + " / " + MAX_VIEWERS;
    ui.viewerList.replaceChildren();

    if (state.viewers.size === 0) {
      const empty = document.createElement("span");
      empty.className = "muted";
      empty.textContent = "Ninguém entrou ainda. Compartilhe o convite para começar.";
      ui.viewerList.appendChild(empty);
      return;
    }

    let index = 1;
    state.viewers.forEach(() => {
      const chip = document.createElement("span");
      chip.className = "viewer-chip";
      chip.textContent = "Espectador " + index++;
      ui.viewerList.appendChild(chip);
    });
  }

  function createHostRoom(attempt = 0) {
    if (attempt >= 8) {
      setStatus("Não foi possível reservar um código. Tente criar a sala novamente.", "host");
      ui.shareButton.disabled = true;
      return;
    }

    const code = generateRoomCode();
    setStatus("Reservando sua sala...", "host");
    let opened = false;
    let peer;

    try {
      peer = makePeer(code);
    } catch (error) {
      setStatus(error.message, "host");
      return;
    }
    state.peer = peer;

    peer.on("open", (peerId) => {
      opened = true;
      state.room = peerId;
      ui.hostRoomCode.textContent = peerId;
      ui.hostStatus.textContent = "Sala criada. Copie o convite e compartilhe com seus espectadores.";
      ui.shareButton.disabled = false;
      ui.copyInvite.disabled = false;
      renderViewers();
    });

    peer.on("connection", handleViewerConnection);

    peer.on("error", (error) => {
      if (error.type === "unavailable-id" && !opened && state.peer === peer) {
        peer.destroy();
        createHostRoom(attempt + 1);
        return;
      }
      if (state.peer === peer) setStatus(peerErrorMessage(error), "host");
    });

    peer.on("disconnected", () => {
      if (state.peer === peer) setStatus("Sinalização desconectada. A transmissão existente pode continuar, mas novas entradas ficam indisponíveis.", "host");
    });
  }

  function handleViewerConnection(connection) {
    if (state.role !== "host" || !state.peer || state.viewers.has(connection.peer)) {
      connection.close();
      return;
    }

    if (state.viewers.size >= MAX_VIEWERS) {
      connection.on("open", () => {
        connection.send({ type: "room-full" });
        connection.close();
      });
      return;
    }

    const viewer = { connection, call: null };
    state.viewers.set(connection.peer, viewer);

    connection.on("open", () => {
      connection.send({ type: "accepted" });
      renderViewers();
      if (state.localStream) callViewer(connection.peer);
    });

    connection.on("data", (message) => {
      if (message && message.type === "leave") connection.close();
    });

    connection.on("close", () => {
      const current = state.viewers.get(connection.peer);
      if (current && current.call) current.call.close();
      state.viewers.delete(connection.peer);
      renderViewers();
    });

    connection.on("error", (error) => {
      console.warn("Conexão com espectador:", error);
      connection.close();
    });
  }

  function callViewer(viewerId) {
    const viewer = state.viewers.get(viewerId);
    if (!viewer || !state.peer || !state.localStream || viewer.call) return;

    try {
      const call = state.peer.call(viewerId, state.localStream, {
        metadata: { kind: "screen", quality: ui.qualitySelect.value }
      });
      if (!call) {
        setStatus("Não foi possível iniciar o vídeo para um espectador.", "host");
        return;
      }
      viewer.call = call;
      call.on("error", (error) => console.warn("Chamada de vídeo:", error));
      call.on("close", () => {
        const current = state.viewers.get(viewerId);
        if (current && current.call === call) current.call = null;
      });
    } catch (error) {
      console.error(error);
      setStatus("Falha ao iniciar a transmissão para um espectador.", "host");
    }
  }

  async function startSharing() {
    if (!navigator.mediaDevices || !navigator.mediaDevices.getDisplayMedia) {
      setStatus("O compartilhamento exige HTTPS e um navegador compatível.", "host");
      return;
    }

    const profile = PROFILES[ui.qualitySelect.value] || PROFILES.light;
    ui.shareButton.disabled = true;
    ui.shareButton.querySelector("span").textContent = "Aguardando sua escolha...";

    try {
      const stream = await navigator.mediaDevices.getDisplayMedia({
        video: {
          width: { ideal: profile.width, max: profile.width },
          height: { ideal: profile.height, max: profile.height },
          frameRate: { ideal: profile.fps, max: profile.fps }
        },
        audio: false
      });

      state.localStream = stream;
      const track = stream.getVideoTracks()[0];
      if (track) {
        track.contentHint = "detail";
        track.addEventListener("ended", () => stopSharing(false), { once: true });
      }

      ui.qualitySelect.disabled = true;
      ui.shareButton.querySelector("span").textContent = "Parar compartilhamento";
      ui.shareButton.disabled = false;
      setStatus("Sua tela está sendo compartilhada. Envie o convite para quem vai assistir.", "host");

      for (const viewerId of state.viewers.keys()) callViewer(viewerId);
    } catch (error) {
      ui.shareButton.querySelector("span").textContent = "Compartilhar tela";
      ui.shareButton.disabled = false;
      setStatus(error.name === "NotAllowedError"
        ? "Compartilhamento cancelado ou permissão negada."
        : "Não foi possível compartilhar a tela: " + error.message, "host");
    }
  }

  async function stopSharing(stopTracks) {
    const stream = state.localStream;
    if (!stream) return;

    state.localStream = null;
    ui.qualitySelect.disabled = false;

    if (stopTracks) stream.getTracks().forEach(track => track.stop());

    state.viewers.forEach((viewer) => {
      try { viewer.connection.send({ type: "stream-ended" }); } catch {}
      if (viewer.call) viewer.call.close();
      viewer.call = null;
    });

    ui.shareButton.querySelector("span").textContent = "Compartilhar tela";
    ui.shareButton.disabled = false;
    setStatus("Compartilhamento parado. Você pode iniciar novamente.", "host");
  }

  function acceptIncomingCall(call) {
    if (state.role !== "viewer") {
      call.close();
      return;
    }

    if (state.viewerCall && state.viewerCall !== call) state.viewerCall.close();
    state.viewerCall = call;

    call.on("stream", (stream) => {
      ui.remoteVideo.srcObject = stream;
      ui.videoShell.classList.remove("hidden");
      ui.waitingCard.classList.add("hidden");
      ui.leaveButton.classList.remove("hidden");
      ui.viewerStats.textContent = "WebRTC direto";
      ui.remoteVideo.play().catch(() => setStatus("Toque em reproduzir para iniciar o vídeo.", "viewer"));
      setStatus("Conectado. Você está assistindo à tela do host.", "viewer");
    });

    call.on("close", () => {
      if (state.viewerCall === call) state.viewerCall = null;
      showWaiting("O host parou o compartilhamento. Aguarde a próxima transmissão.");
    });

    call.on("error", (error) => {
      console.warn("Vídeo recebido:", error);
      setStatus("A conexão de vídeo foi interrompida.", "viewer");
    });

    // O espectador recebe somente o vídeo; não envia câmera ou microfone.
    call.answer();
  }

  function showWaiting(message) {
    ui.remoteVideo.pause();
    ui.remoteVideo.srcObject = null;
    ui.videoShell.classList.add("hidden");
    ui.waitingCard.classList.remove("hidden");
    ui.viewerStats.textContent = "Aguardando transmissão...";
    setStatus(message, "viewer");
  }

  async function joinRoom() {
    const room = ui.roomCodeInput.value.trim().toUpperCase();
    if (!/^[A-HJ-NP-Z2-9]{6}$/.test(room)) {
      setStatus("Digite um código válido de 6 caracteres.", "viewer");
      return;
    }
    if (!window.Peer) {
      setStatus("A biblioteca de conexão não carregou. Atualize a página.", "viewer");
      return;
    }

    ui.joinButton.disabled = true;
    setStatus("Conectando ao servidor de sinalização...", "viewer");

    let peer;
    try {
      peer = makePeer();
    } catch (error) {
      setStatus(error.message, "viewer");
      ui.joinButton.disabled = false;
      return;
    }

    state.peer = peer;
    peer.on("call", acceptIncomingCall);
    peer.on("error", (error) => {
      setStatus(peerErrorMessage(error), "viewer");
      if (error.type === "peer-unavailable" || error.type === "network") ui.joinButton.disabled = false;
    });

    peer.on("open", () => {
      const connection = peer.connect(room, { reliable: true, metadata: { role: "viewer" } });
      state.viewerConnection = connection;

      connection.on("open", () => {
        state.room = room;
        ui.leaveButton.classList.remove("hidden");
        setStatus("Você entrou na sala. Aguardando o host compartilhar a tela...", "viewer");
      });

      connection.on("data", (message) => {
        if (!message || typeof message !== "object") return;
        if (message.type === "room-full") {
          setStatus("Essa sala já atingiu o limite de espectadores.", "viewer");
          resetViewer();
          ui.joinButton.disabled = false;
        } else if (message.type === "stream-ended") {
          showWaiting("O host parou o compartilhamento. Aguarde a próxima transmissão.");
        }
      });

      connection.on("close", () => {
        if (state.role === "viewer") {
          showWaiting("A conexão com a sala foi encerrada.");
          ui.joinButton.disabled = false;
        }
      });

      connection.on("error", (error) => {
        console.warn("Sala:", error);
        setStatus("Não foi possível entrar nessa sala.", "viewer");
        ui.joinButton.disabled = false;
      });
    });

    peer.on("disconnected", () => {
      if (state.role === "viewer") setStatus("Conexão com a sinalização perdida. O vídeo atual pode continuar.", "viewer");
    });
  }

  function clearPeer() {
    if (state.peer) {
      const peer = state.peer;
      state.peer = null;
      try { peer.destroy(); } catch (error) { console.warn(error); }
    }
  }

  function resetHost() {
    if (state.localStream) {
      const stream = state.localStream;
      state.localStream = null;
      stream.getTracks().forEach(track => track.stop());
    }
    state.viewers.forEach(viewer => {
      if (viewer.call) viewer.call.close();
      viewer.connection.close();
    });
    state.viewers.clear();
    clearPeer();
    state.room = null;
    ui.hostRoomCode.textContent = "------";
    ui.hostStatus.textContent = "Sala encerrada.";
    ui.shareButton.disabled = true;
    ui.qualitySelect.disabled = false;
    ui.shareButton.querySelector("span").textContent = "Compartilhar tela";
    ui.copyInvite.disabled = true;
    renderViewers();
  }

  function resetViewer() {
    if (state.viewerCall) {
      state.viewerCall.close();
      state.viewerCall = null;
    }
    if (state.viewerConnection) {
      try { state.viewerConnection.close(); } catch {}
      state.viewerConnection = null;
    }
    clearPeer();
    state.room = null;
    ui.remoteVideo.pause();
    ui.remoteVideo.srcObject = null;
    ui.videoShell.classList.add("hidden");
    ui.waitingCard.classList.remove("hidden");
    ui.leaveButton.classList.add("hidden");
    ui.viewerStats.textContent = "Aguardando transmissão...";
    ui.joinButton.disabled = false;
  }

  async function copyInvite() {
    if (!state.room) return;
    const invite = new URL("./", window.location.href);
    invite.searchParams.set("room", state.room);
    try {
      await navigator.clipboard.writeText(invite.toString());
      showToast("Link de convite copiado.");
    } catch {
      showToast("Não foi possível copiar. Código: " + state.room);
    }
  }

  $("chooseHost").addEventListener("click", () => {
    showPanel("host");
    ui.hostStatus.textContent = "Conectando ao servidor de salas...";
    createHostRoom();
  });

  $("chooseViewer").addEventListener("click", () => {
    showPanel("viewer");
    const room = new URLSearchParams(window.location.search).get("room");
    if (room) ui.roomCodeInput.value = room.toUpperCase();
  });

  $("hostBack").addEventListener("click", () => {
    resetHost();
    showHome();
  });

  $("viewerBack").addEventListener("click", () => {
    resetViewer();
    showHome();
  });

  ui.shareButton.addEventListener("click", () => {
    if (state.localStream) stopSharing(true);
    else startSharing();
  });

  $("endRoomButton").addEventListener("click", () => {
    resetHost();
    showHome();
    showToast("Sala encerrada.");
  });

  ui.copyInvite.addEventListener("click", copyInvite);
  ui.joinButton.addEventListener("click", joinRoom);
  ui.roomCodeInput.addEventListener("input", () => {
    ui.roomCodeInput.value = ui.roomCodeInput.value.toUpperCase().replace(/[^A-HJ-NP-Z2-9]/g, "").slice(0, 6);
  });
  ui.roomCodeInput.addEventListener("keydown", event => {
    if (event.key === "Enter") joinRoom();
  });
  ui.leaveButton.addEventListener("click", () => {
    resetViewer();
    showHome();
  });

  const initialRoom = new URLSearchParams(window.location.search).get("room");
  if (initialRoom) {
    showPanel("viewer");
    ui.roomCodeInput.value = initialRoom.toUpperCase().replace(/[^A-HJ-NP-Z2-9]/g, "").slice(0, 6);
  }
})();
