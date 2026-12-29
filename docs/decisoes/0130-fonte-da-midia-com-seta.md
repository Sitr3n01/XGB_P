# 0130 — Fonte da mídia: a que toca aparece, e uma seta troca

- **Status:** Aceita; no código público, sem release. Testada pelo autor com o controle.
- **Data:** 2026-12-29
- **Revisa:** a escolha da fonte das ADRs [0015](0015-player-de-midia-na-home.md) e [0047](0047-midia-intencoes-fontes-e-retorno-dos-sliders.md)

## Contexto

O player mostrava sempre o mesmo aplicativo, mesmo com vídeo no navegador. **Causa:** o Windows devolve a sessão atual num objeto COM diferente dos da lista. A barra comparava os objetos, então nenhuma sessão era reconhecida como a atual.

## Decisão

1. **A sessão atual é reconhecida pelo aplicativo.** Com duas do mesmo aplicativo, vale a que informa o mesmo estado, duração e momento.
2. **Ordem de escolha:** a que a pessoa escolheu; a que está tocando (com várias, a que começou por último ou a atual do Windows); a atual do Windows; a primeira.
3. **A escolha pela seta** fica até a mídia fechar ou outra começar a tocar. Troca de faixa não conta como começo.
4. **Nada troca sob o dedo.** Pausar pela barra mantém o cartão, e com o foco no player outra mídia não toma o lugar.
5. **Visual, como no player do Windows:** com duas ou mais mídias, uma linha em cima com ícone, nome e a seta à direita. Em tela baixa, a seta vai para a linha dos botões. No controle, ela é uma parada própria.
6. **□ troca a fonte** no Início e no Som, sem mover o foco. Com uma mídia só, continua levando ao topo.
7. **O registro** guarda aplicativo, estado, erro e a fonte escolhida. Nunca o título.

## Consequências

Enquanto a barra está fechada, ela não lê mídia. Se duas começaram nesse intervalo, vale a atual do Windows.

## Evidências

`tests/MediaSourceVerification.cs` e `tests/MediaVerification.cs`, com sessões substituídas.
