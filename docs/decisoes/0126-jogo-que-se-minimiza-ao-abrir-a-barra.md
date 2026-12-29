# 0126 — Jogo que se minimiza ao abrir a barra no desktop

- **Status:** Aceita; no código público, sem release. Ensaiada com janelas próprias; falta o teste no jogo que motivou a mudança.
- **Data:** 2026-12-29
- **Relacionadas:** [ADR 0039](0039-preservar-janela-steam-e-foco.md), [ADR 0044](0044-foco-coeso-com-apps-do-windows.md), [ADR 0119](0119-barra-no-desktop-pelo-ps.md)

## Contexto

No desktop, alguns jogos em tela cheia se minimizam no instante em que perdem o foco, e o Windows entrega a frente ao programa seguinte. Nos registros do autor, um único jogo fazia isso, em 6 de 7 aberturas no desktop e em nenhuma das 130 no modo Xbox. A barra podia fechar sem trazer o jogo de volta, por entender que o outro programa era escolha da pessoa.

## Decisão

1. **Trazer o jogo de volta para trás da barra, sem ativá-lo** (`SW_SHOWNOACTIVATE`), com a ordem ajustada antes.
2. **Retomar a frente** quando ela foi herdada por causa da minimização, ou quando ficou sem ninguém.
3. **Só por 1 segundo depois de abrir**, com no máximo 3 pedidos de volta e 4 de foco. Depois disso, a mudança é da pessoa.
4. **Só no desktop confirmado.** O modo Xbox não muda.
5. **Nunca** quando o jogo já estava minimizado, quando outra janela foi para a frente sem ele se minimizar, ou durante pausar, fechar e trocar de aplicativo. A identidade da janela é conferida a cada pedido.
6. **Ao fechar** com a frente ainda no programa que a herdou, a barra a retoma e restaura o jogo.
7. Tamanho, posição e estilo do jogo não mudam. Se a janela usada como referência for de um programa elevado, o Windows recusa entrar atrás dela, e vale a própria barra (`PlaceUnder`).

## Descartado

- **Abrir sem tomar o foco:** o controle iria para a barra e para o jogo ao mesmo tempo.
- **Impedir a minimização:** exigiria mexer dentro do processo do jogo.

## Consequências

O jogo ainda pode piscar ao abrir a barra. Um jogo que se minimize a cada volta fica minimizado depois de 3 pedidos, e a barra o restaura ao fechar.

## Evidências

`tests/GameMinimizeVerification.cs` e `tests/GameMinimizeOpeningVerification.cs`.
