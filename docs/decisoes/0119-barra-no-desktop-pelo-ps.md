# 0119 — Barra no desktop também pelo PS

- **Status:** Aceita; no código público, sem release. Em uso pelo autor; matriz física incompleta.
- **Data:** 2026-12-03
- **Revisa:** a [ADR 0048](0048-wing-opcional-no-desktop.md) (só Win+G no desktop) e a restrição do PS ao modo Xbox da [ADR 0037](0037-ps-e-wing-somente-no-modo-xbox.md). Mantém a regra do teclado automático da [ADR 0087](0087-teclado-automatico-so-com-modo-xbox-estavel.md).

## Contexto

Desde a ADR 0048, uma opção deixava só o Win+G abrir a barra no desktop. Uma leitura dos registros da Steam mostrou que o PS no desktop não é disputado: a Steam só carrega layouts vazios, não abre o Big Picture e não muda o foco.

## Decisão

- A opção vira **"Usar a barra no desktop"** (Configurações → ABRIR A BARRA e bandeja). Com ela ligada e o desktop confirmado pela API, PS, Win+G e bandeja abrem e fecham a barra, com as mesmas regras do modo Xbox para toque curto, atalho e repique.
- O campo `DesktopWinG` do `launch.json` mantém o nome, por compatibilidade. Quem já tinha a opção ligada passa a abrir também pelo PS.
- **Continuam só no modo Xbox:** o teclado virtual abrindo sozinho, a ocultação da barra de tarefas, a volta ao Início do Big Picture ao fechar o último jogo, a lista de apps escondidos pelo shell e o Fotos maximizado.
- Opção desligada ou API incerta bloqueiam tudo. Trocar de modo oculta a barra. O PS que acorda o PC continua sem abri-la.

## Consequências

- No desktop, o Início abre o Big Picture, e o volume do app da frente cai pela metade com a barra aberta, como já acontecia com o Win+G.
- Um jogo em tela cheia pode se minimizar quando a barra toma o foco. A [ADR 0126](0126-jogo-que-se-minimiza-ao-abrir-a-barra.md) trata disso.

## Evidências

`tests/DesktopWinGVerification.cs`, com modo, ponte, HID e preferência substituídos.
