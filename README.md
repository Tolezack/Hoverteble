# Hoverteble Live

Site estático de compartilhamento de tela, preparado para GitHub Pages.

## Publicar no GitHub Pages

1. Abra **Settings → Pages** no repositório.
2. Em **Build and deployment**, selecione **Deploy from a branch**.
3. Escolha a branch \`main\` e a pasta \`/(root)\`.
4. Salve. O site será publicado em:

   https://tolezack.github.io/Hoverteble/

A página inicial está em \`index.html\` na raiz do repositório.

## Como funciona

- O host cria uma sala com um código de seis caracteres.
- O espectador abre o link ou digita o código.
- PeerJS Cloud faz somente a sinalização inicial entre os navegadores.
- Depois da negociação, a tela é enviada diretamente por WebRTC (P2P); o PeerJS Cloud não recebe nem retransmite o vídeo.
- O espectador recebe um único vídeo HTML; não há canvas, gravação ou cópias de frames na aplicação.
- O padrão é Leve: 720p / 24 FPS. Também há perfis 900p / 30 FPS e 1080p / 30 FPS.
- Cada sala aceita até quatro espectadores para limitar o upload necessário do host.

## Limitações de rede

Uma pequena parte das redes não permite conexão P2P direta (por exemplo, alguns NATs simétricos ou firewalls). Nessas redes pode ser necessário um servidor TURN; nesse caso o vídeo pode ser retransmitido pelo TURN. O PeerJS Cloud é um serviço externo gratuito de sinalização, sujeito à disponibilidade e às condições do serviço. A documentação do PeerJS explica as limitações de NAT e TURN.

O desempenho real depende da máquina do host, da rede e do navegador. O perfil Leve reduz resolução e quadros por segundo, mas não garante ausência total de travamentos.

## Desenvolvimento local

Como a página agora usa PeerJS Cloud, não é necessário executar o servidor Node antigo para testar a versão estática. Basta servir a pasta pela rede local em HTTPS ou localhost; por exemplo:

    python -m http.server 8000

Depois abra http://localhost:8000. Em localhost o navegador libera a captura de tela.
