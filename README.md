# Hoverteble Live

Aplicação web leve para compartilhar a tela entre navegadores usando WebRTC.

## Como funciona

- O host cria uma sala temporária e compartilha um código ou link.
- O navegador do host captura a tela após a permissão do usuário.
- O vídeo é enviado diretamente do host para cada espectador por WebRTC.
- O servidor Node.js só faz a sinalização da conexão e entrega os arquivos do site. Ele não recebe, grava nem retransmite o vídeo.
- O espectador usa um único elemento de vídeo HTML. Não há canvas, gravação ou cópias de frames na aplicação.

O modo padrão é **Leve (720p / 24 FPS / até cerca de 1,1 Mbps por espectador)**. As opções equilibrada e nítida aumentam resolução e consumo de rede. O limite padrão é de quatro espectadores por sala para evitar que o upload do host fique sobrecarregado. Altere MAX_VIEWERS para ajustar esse limite.

## Executar localmente

Requer Node.js 20 ou superior.

    npm install
    npm start

Abra http://localhost:3000. Para testar com outra pessoa fora do computador, publique a aplicação em um serviço HTTPS.

## Publicar no Render

1. Envie este repositório ao GitHub.
2. No Render, escolha New → Blueprint e conecte o repositório.
3. O arquivo render.yaml cria o serviço web e executa npm install e npm start.
4. Abra a URL HTTPS gerada pelo Render.

O navegador só permite capturar a tela em contexto seguro (HTTPS; localhost é permitido para testes).

## Rede e limitações

A mídia é P2P: cada espectador recebe uma conexão direta do host. Isso poupa o servidor e mantém o consumo do espectador baixo, mas o upload do host cresce com o número de espectadores. Para grupos maiores, a arquitetura ideal é um SFU dedicado.

O projeto usa servidores STUN públicos para tentar estabelecer a conexão direta. Algumas redes, firewalls e tipos de NAT exigem um servidor TURN; nesses casos a conexão pode não funcionar até que um TURN seja configurado em rtcConfig dentro de public/app.js. TURN pode retransmitir mídia e exige um serviço próprio.

A qualidade real também depende do computador que transmite, do navegador, da conexão e da tela compartilhada. O perfil leve reduz o trabalho de decodificação para quem assiste, mas não pode garantir ausência total de travamentos em toda rede ou dispositivo.

## Variáveis de ambiente

- PORT: porta HTTP (padrão 3000).
- MAX_VIEWERS: máximo de espectadores por sala (padrão 4, limitado entre 1 e 12).
