# 0122 — Tela do PC por aparelho, com as opções do próprio Sunshine

- **Status:** Aceita como orientação de configuração; a troca para uma TV 16:9 não foi testada.
- **Data:** 2026-12-28
- **Relacionada:** [ADR 0120](0120-remote-play-com-sunshine-e-moonlight.md) (o Sunshine é o único dono da tela)

## Contexto

Um monitor ultrawide deixa faixas numa TV ou num celular de outra proporção. No Sunshine `v2026.914.233613` (`src/display_device.cpp`, `src/nvhttp.cpp`), a tela é preparada ao iniciar ou retomar uma sessão, `dd_mode_remapping` troca a resolução pedida por outra, e o estado anterior é gravado e restaurado.

## Decisão

1. **Sem tela virtual.** O próprio monitor muda durante a sessão, pelo mapa de resoluções do Sunshine: um pedido 16:9 usa um modo 16:9 que o monitor aceite; qualquer outro mantém a tela como está.
2. **`verify_only`:** o Sunshine não liga nem desliga telas. Taxa de atualização e HDR não mudam.
3. **Volta ao desconectar** (`dd_config_revert_on_disconnect`).
4. **A barra continua só lendo.** Quem altera o Sunshine é a pessoa, na página dele.

## Consequências

- Depende de "Otimizar configurações de jogo" ligado no Moonlight.
- Um jogo aberto antes da conexão pode manter o tamanho antigo. O caminho seguro é conectar primeiro.
- Se o Sunshine for encerrado à força no meio da sessão, a tela pode ficar no modo trocado até ele abrir de novo.
- `verify_only` ainda muda resolução, taxa e HDR quando configurado para isso; só não liga nem desliga telas. O painel reconhece essa mudança.

## Evidências

Leitura do código do Sunshine e `tests/RemotePlayVerification.cs`.
