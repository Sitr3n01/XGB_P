# 0131 — Um molde só para as linhas dos painéis

- **Status:** Aceita; no código público, sem release.
- **Data:** 2026-12-29
- **Relacionada:** [ADR 0112](0112-trilho-lateral-como-opcao-e-ordem-das-configuracoes.md) (ordem das Configurações)

## Contexto

Medidos na árvore real todos os botões e sliders das Configurações, 26 dos 31 controles da página principal seguiam o mesmo molde. Os outros tinham altura, letra e margem próprias. A mesma medição nos demais painéis achou diferenças em Energia, Som, Gravação e Desempenho.

## Decisão

1. **Molde:** altura 40, texto a 12 das duas bordas, letra 16 (estado em 14), 5 entre linhas. Só `ConnectionButton`, `ToggleSetting`, `OutsideRow`, `PanelButton` e `ConfirmationText` criam linhas.
2. **Quem abre outro programa** mostra ↗ no fim da linha.
3. **Slider sem cartão, com nome, valor e barra nas bordas do texto**, como o painel AMD já fazia.
4. As setas ▾ e ↗ vão para o fim da linha (`SetPanelLabel`), e os títulos do Som e do Desempenho têm o tamanho dos outros.
5. Lojas, Programas, Início e os registros do Histórico mantêm o desenho próprio.

## Consequências

`VerifySettingsSpacing` e `VerifyPanelRows` medem as linhas e recusam molde diferente ou nome cortado. Linha nova precisa passar por eles.

## Evidências

`tests/SettingsSpacingVerification.cs` e `tests/PanelRowsVerification.cs`.
