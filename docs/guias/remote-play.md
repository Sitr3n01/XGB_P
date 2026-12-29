# Remote Play — instalar, usar e desfazer

O PC transmite com o **Sunshine**, e o outro aparelho recebe com o **Moonlight**. O XGB_P mostra o estado, guarda os perfis e abre as páginas certas. Ele não instala nada, não vê senha nem PIN e não altera o Moonlight. Decisões: ADRs [0120](../decisoes/0120-remote-play-com-sunshine-e-moonlight.md) a [0123](../decisoes/0123-barra-pelo-controle-do-aparelho.md).

O escopo é a rede da casa. Não abra portas no roteador nem ligue o `UPnP` do Sunshine.

## Instalar o Sunshine

Use o [instalador oficial](https://github.com/LizardByte/Sunshine/releases). O código conferido é o da versão `2026.914.233613`; com outra, o painel avisa, continua validando cada resposta e deixa a barra pelo celular indisponível.

1. **Instale como serviço.** A versão portátil não serve para abrir a barra pelo celular.
2. **Crie a senha antes de liberar a rede.** Abra <https://localhost:47990> no próprio PC, aceite o certificado do Sunshine e crie o usuário e a senha. Enquanto não houver senha, quem alcançar essa página pode criá-la, e ela permite cadastrar programas que rodam no PC.
3. **Confira o firewall.** Prefira regras só para redes privadas e para a mesma sub-rede, sem expor a porta da administração a outros aparelhos.

## Parear

1. No aparelho, abra o Moonlight e escolha o PC. Se ele não aparecer, use **Adicionar PC manualmente** com o endereço de **Remote Play → Rede e endereços**. Isso é comum quando o Wi-Fi e o cabo estão em sub-redes diferentes.
2. O Moonlight mostra um PIN.
3. Na barra, **Parear um aparelho → Abrir a página do PIN**. Entre com a senha do Sunshine e digite o PIN.

A barra não confirma o pareamento. A lista de clientes na administração do Sunshine é a referência.

## Jogar

- No Moonlight, abra **Desktop**. Evite **Steam Big Picture** no modo Xbox: ao encerrar, ele pede à Steam que feche o Big Picture.
- Comece com SDR e som estéreo.
- **Em sessão** diz que há uma transmissão aberta, mas não para qual aparelho. Se o aparelho cair, o estado demora cerca de 10 s para mudar.
- **Barras nos quatro lados ou imagem pixelada no celular:** o Moonlight está em 720p. Escolha a resolução nativa e confira a taxa de bits depois, porque ela muda junto.
- **Conecte antes de abrir o jogo.** Um jogo já aberto pode manter o tamanho antigo.

## Controle do aparelho

O Sunshine precisa de um driver para criar o controle no PC. O `ViGEmBus` funciona, mas não recebe correções desde 2023 e roda no kernel do Windows: instalar é decisão sua. Na administração do Sunshine, escolha **DualShock 4**. Um Xbox 360 abriria a barra pelo botão Guia sem conseguir navegar.

## Abrir a barra pelo celular

1. Em **Remote Play**, ligue **Abrir a barra pelo celular**. Vem desligado.
2. Para usar no desktop, ligue também **Configurações → Usar a barra no desktop**.
3. Conecte pelo Moonlight e aperte **PS** no controle ligado ao celular.

- **Quem abre comanda.** O outro controle só consegue fechar, com o PS.
- **Fora de uma sessão**, o controle do aparelho é ignorado.
- **Se a conexão cair com a barra aberta**, ela continua aberta no PC, e o controle local assume.
- **Não funcionou?** O texto abaixo do interruptor diz o motivo.

## Tela de outra proporção

A barra não muda a tela na transmissão. Se o monitor for ultrawide e o aparelho for 16:9, o Sunshine pode trocar a resolução durante a sessão e voltar ao desconectar: `dd_configuration_option`, `dd_mode_remapping` e `dd_config_revert_on_disconnect`, na administração dele ([ADR 0122](../decisoes/0122-tela-por-aparelho-pelo-sunshine.md)). Depende de "Otimizar configurações de jogo" ligado no Moonlight.

## Perfis

São anotações do que escolher no Moonlight de cada aparelho, com avisos quando não combinam com o que foi lido do PC. Pontos de partida, não garantias:

| Perfil | Vídeo | Codec | Bitrate |
|---|---|---|---:|
| Celular | 2340×1080 a 60 ou 120, ou 3120×1440 a 120 | AV1, reserva HEVC | 25, 40 ou 55 Mbps |
| Celular na TV | 2560×1440 a 60, ou 3840×2160 a 60 | AV1, reserva HEVC | 35 ou 50 Mbps |
| Notebook na TV | 1920×1080 a 60, ou 3840×2160 a 30 | HEVC | 20 ou 30 Mbps |
| Notebook | 1920×1080 a 60 | HEVC | 20 Mbps |

Depois de jogar, registre em **perfil → Seu teste** se foi aprovado ou falhou. Mudar o perfil apaga o resultado.

## O que foi testado

| Caso | Resultado |
|---|---|
| Celular na resolução nativa a 120 FPS, em sessão curta | APROVADO |
| "Em sessão" ao conectar e ao encerrar | APROVADO |
| PS do celular abre, navega e fecha a barra no desktop, e abre sobre o Big Picture | APROVADO |
| Notebook na TV em 4K a 30 Hz, com 80 Mbps (latência muito alta) | FALHOU |
| PS do celular dentro de um jogo | NÃO TESTADO |
| Queda da conexão, sessão longa e os dois controles ao mesmo tempo | NÃO TESTADO |
| Celular na TV | NÃO TESTADO |

## Desligar e desfazer

- **Só a integração:** Remote Play → Integração com o Sunshine. O Sunshine e os jogos continuam como estão.
- **Preferências:** `%LOCALAPPDATA%\XGB_P\settings\remoteplay.json`. Apagar o arquivo volta ao padrão, com a integração desligada.
- **Um aparelho:** remova o perfil na barra e o pareamento na administração do Sunshine.
- **O Sunshine e o ViGEmBus:** desinstale pelos Aplicativos do Windows e confira as regras de firewall.
