# 0129 — Fundo dos painéis com o desfoque do Windows

- **Status:** Aceita; no código público, sem release. Em uso no desktop; sobre um jogo e no modo Xbox, não testada.
- **Data:** 2026-12-29
- **Substitui:** o tom sólido dos painéis da [ADR 0128](0128-cor-do-windows-nos-paineis.md)

## Contexto

O objetivo era o padrão do próprio Windows. O calendário e as notificações usam Acrílico com um tom escuro da cor do tema. O Mica usa só o papel de parede registrado no Windows, e a Microsoft o recomenda para janelas de aplicativo, não para painéis que abrem e fecham.

## Decisão

1. **Configurações → INTERFACE → Fundo dos painéis**, aplicado e salvo na hora (`PanelMaterial` em `appearance.json`):

   | Opção | Tom sobre o desfoque |
   |---|---|
   | Acrílico neutro | `#202020`, 190 de 255 |
   | Cor do tema | tom escuro 2 da cor do Windows, 165 de 255 |
   | **Cor do tema escura** (padrão) | tom escuro 3, 175 de 255 |
   | Sólido | os cinzas de antes |

2. **Desfoque pelo compositor do Windows** (`src/lib/windows/PanelBackdrop.cs`): uma janela própria, logo abaixo da barra, sem clique nem foco. Só APIs públicas (`Windows.UI.Composition` e `DWMWA_USE_HOSTBACKDROPBRUSH`).
3. **Entrada e saída com desfoque:** o painel surge no lugar, e só o conteúdo desliza. São duas janelas, e num deslize longo o fundo chegava antes dos textos.
4. **Nunca um painel sem fundo.** Transparência desligada no Windows, erro do compositor, cor do tema ilegível ou janela escondida pelo shell voltam ao sólido.
5. **Legibilidade:** os textos são medidos sobre um fundo claro já desfocado, e um tema muito claro é escurecido até passar.
6. **Teste automático nunca mostra a janela na tela** (`PlaceWindow`): um teste que mostrava os painéis transparentes por cima do trabalho da pessoa motivou a regra.

## Descartado

- **`SetWindowCompositionAttribute`:** não documentado, e só arredonda com o canto pequeno.
- **Copiar a tela e desfocar:** congelaria o fundo e atrasaria a abertura.
- **Mica:** ver o contexto.

## Consequências

- Num teste próprio com a placa de vídeo sob carga, a mediana foi de 567,5 quadros por segundo sem a barra, 562,2 com o painel sólido e 561,6 com o desfoque. Não é um jogo real.
- As listas flutuantes e as dicas continuam opacas.

## Evidências

`tests/PanelMaterialVerification.cs`, com o compositor substituído. As imagens do README são da 3.0.0 e mostram o fundo sólido.
