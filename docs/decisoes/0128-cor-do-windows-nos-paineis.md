# 0128 — Seguir a cor do Windows no contorno

- **Status:** Substituída em parte pela [ADR 0129](0129-fundo-dos-paineis-com-desfoque-do-windows.md). O tom sólido nos painéis foi reprovado e removido; a opção ficou só para o contorno.
- **Data:** 2026-12-29
- **Revisa:** a [ADR 0055](0055-destaque-do-windows-com-contraste.md), que não tinha opção para desligar

## Contexto

O contorno do foco segue o destaque do Windows desde a ADR 0055. Faltava uma opção para desligar isso, e o pedido incluía levar a cor aos painéis.

## Decisão

1. **Configurações → INTERFACE → Contorno com a cor do Windows**, ligada de fábrica, aplicada na hora e salva em `appearance.json` (`OwnColors`). Arquivos antigos continuam seguindo o Windows.
2. **Ligada:** contorno, preenchimentos e textos de destaque como na ADR 0055.
3. **Desligada:** cores próprias da barra, com contorno verde. A cor do Windows nem é lida.
4. Erros, avisos, vermelho de fechar, interruptores e o teclado virtual não mudam.

A primeira versão também dava aos cinzas dos painéis o matiz do destaque, sem desfoque. O autor não gostou do resultado, e a ADR 0129 trocou essa parte.

## Evidências

`tests/AccentVerification.cs`.
