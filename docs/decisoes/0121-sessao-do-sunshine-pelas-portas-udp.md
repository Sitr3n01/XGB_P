# 0121 — Sessão do Sunshine pelas portas UDP e teste registrado pela pessoa

- **Status:** Aceita; no código público, sem release. Conferida na abertura e no fechamento de uma transmissão real; a queda do aparelho não foi testada.
- **Data:** 2026-12-28
- **Revisa:** a [ADR 0120](0120-remote-play-com-sunshine-e-moonlight.md), que tratava a transmissão ativa como não observável sem a senha.

## Contexto

O `/serverinfo` só diz se há um aplicativo aberto, e isso continua depois que o aparelho desconecta. No código do Sunshine `v2026.914.233613` (`src/stream.cpp`), as portas UDP de vídeo (base + 9), controle (base + 10) e áudio (base + 11) só existem enquanto há sessão. O Windows informa qual processo é dono de cada porta, sem administrador e sem tráfego.

## Decisão

1. **"Em sessão"** aparece quando o `/serverinfo` é válido e as portas de vídeo e de controle são do processo do Sunshine. As duas fechadas dizem que não há transmissão. Qualquer outro caso fica "não confirmado". Numa versão do Sunshine que não foi conferida, portas fechadas também ficam "não confirmado".
2. O painel diz que o Sunshine não informa para qual aparelho, e nada afirma sobre imagem ou qualidade.
3. **O resultado do teste é da pessoa:** Não testado, Aprovado ou Falhou, com a data. A barra nunca preenche sozinha, e mudar o perfil volta para "Não testado".
4. **"Desktop" é o aplicativo recomendado** no Moonlight. O "Steam Big Picture" que vem com o Sunshine pede para fechar o Big Picture ao encerrar, e ele é a tela do modo Xbox.

## Descartado

- **Ler o `sunshine.log`:** os textos podem mudar a cada versão, e o arquivo contém endereços de rede.
- **Guardar a senha administrativa.**

## Consequências

- Se o aparelho cair sem avisar, o estado pode continuar "Em sessão" por cerca de 10 s, o limite padrão do Sunshine.
- A regra depende de detalhes internos do Sunshine e precisa ser conferida a cada versão nova.

## Evidências

`tests/RemotePlayVerification.cs`, com a tabela de portas substituída.
