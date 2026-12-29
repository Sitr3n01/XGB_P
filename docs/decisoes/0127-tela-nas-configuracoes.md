# 0127 — Resolução, taxa de atualização e várias telas nas Configurações

- **Status:** Aceita; no código público, sem release. Testada pelo autor numa troca de resolução com volta pedida; a volta automática, "Manter" e a segunda tela, não.
- **Data:** 2026-12-29
- **Relacionadas:** [ADR 0112](0112-trilho-lateral-como-opcao-e-ordem-das-configuracoes.md) (ordem das Configurações), [ADR 0111](0111-tv-integrada-comandos-automacao-e-retomada.md) (TV), [ADR 0120](0120-remote-play-com-sunshine-e-moonlight.md) (Sunshine e tela)

## Contexto

Trocar resolução, taxa de atualização e modo de exibição pelo controle, sem abrir as Configurações do Windows.

## Decisão

1. **Configurações → TELA → Resolução e telas**, com página própria:
   - **Modo de exibição:** Só a tela do PC, Duplicar, Estender, Só a segunda tela. São os quatro do Win+P e exigem mais de uma tela conectada.
   - **Resolução** e **Taxa de atualização** de cada tela ativa, só com os modos que o Windows informa. Uma resolução nova mantém a taxa atual ou usa a maior abaixo dela.
   - **Abrir Tela no Windows**, para HDR, escala e posição.
2. **Toda mudança vale só até confirmar.** A barra pergunta "Manter esta tela?" e volta sozinha em **20 segundos**. O foco começa em **Voltar agora**: um aperto repetido no escuro desfaz, nunca confirma.
3. **Redes de segurança**, porque um erro aqui deixa a pessoa sem imagem:
   - o estado exato é guardado antes;
   - a resolução em teste não é gravada, então reiniciar o PC já a desfaz;
   - um marcador em `settings\tela-em-teste.txt` desfaz o teste na abertura seguinte, se a barra cair;
   - uma guarda fora da interface devolve a tela em 40 segundos, se a janela travar;
   - encerrar a barra no meio do teste devolve a tela.
4. **Conferir o resultado:** depois de aplicar, a barra lê a tela de novo. Se o Windows não aplicou o pedido, ela desfaz e avisa.
5. **Durante uma transmissão do Remote Play, não muda.** Nessa hora, a tela é do Sunshine.
6. HDR, VRR, escala, rotação e cor não são tocados.

## Consequências

- Com a automação da TV ligada, mudar o modo de exibição aciona as regras dela, como o Win+P.
- As taxas aparecem em números inteiros. 59 Hz costuma ser 59,94.
- Mudar a tela com um jogo aberto pode fazê-lo mudar de tamanho ou se minimizar.

## Evidências

`tests/ScreenVerification.cs`, com telas, relógio e marcador substituídos, e `tests/FlyoutVerification.cs`, que confere as listas inteiras com e sem o trilho lateral.
