# 0123 — Barra pelo controle do aparelho remoto, só com a sessão provada

- **Status:** Aceita; no código público, sem release. Testada pelo autor no desktop e sobre o Big Picture; dentro de um jogo, não.
- **Data:** 2026-12-28
- **Revisa:** a [ADR 0120](0120-remote-play-com-sunshine-e-moonlight.md), que deixava o PS remoto fora da barra
- **Relacionadas:** [ADR 0004](0004-dualsense-nativo-via-virtual-dsx.md) (só leitura), [ADR 0119](0119-barra-no-desktop-pelo-ps.md), [ADR 0121](0121-sessao-do-sunshine-pelas-portas-udp.md)

## Contexto

De longe, a pessoa joga com um controle ligado ao celular, e a barra só lia o DualSense. O Sunshine cria no PC um DualShock 4 pelo `ViGEmBus`, e o DSX usa outro driver.

## Decisão

1. **Opção desligada de fábrica:** Remote Play → **Abrir a barra pelo celular** (`OpenBar`, em `remoteplay.json`).
2. **Só com a sessão provada.** As portas UDP de vídeo e de controle precisam ser do mesmo processo, filho do serviço do Sunshine, na versão conferida. Resposta ausente ou contraditória conta como "não". A prova é refeita a cada PS.
3. **Só o DualShock 4 do ViGEmBus.** Sem sessão, nenhum dispositivo é procurado nem aberto. Nada é enviado ao controle.
4. **As regras de abertura não mudam:** modo Xbox, ou desktop com a opção ligada. Modo desconhecido bloqueia.
5. **Quem abre a barra comanda.** Só esse lado navega até ela fechar; o PS de qualquer controle fecha.
6. **Queda de rede:** um estado repetido por 3 s conta como solto. Quando a sessão acaba, nada é concluído, e a barra fica aberta para o controle local.
7. **Energia:** a confirmação avisa que a transmissão termina e que o PC pode não ligar de novo à distância.
8. **DualSense criado no ViGEmBus é recusado** na leitura local.

## Consequências

- O PS remoto é visto pela Steam, então segue o ciclo das ADRs 0041 a 0043.
- O Sunshine precisa estar instalado como serviço. A versão portátil deixa a opção indisponível, com o motivo no painel.
- **Limite aceito:** durante uma sessão, um DualShock 4 criado por outro programa no ViGEmBus não se distingue do controle do aparelho.

## Descartado

DualSense virtual do Sunshine (confundido com o local), Xbox 360 virtual (abre, mas não navega) e aceitar qualquer DualShock 4 sem provar a sessão.

## Evidências

`tests/RemotePadVerification.cs`, com sessão, dispositivos e relatórios substituídos.
