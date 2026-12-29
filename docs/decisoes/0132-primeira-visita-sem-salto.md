# 0132 — Primeira visita sem salto na animação

- **Status:** Aceita; no código público, sem release. Aprovada pelo autor em uso.
- **Data:** 2026-12-29
- **Relacionadas:** [ADR 0124](0124-canal-da-steam-provado-por-uso.md) (tempo de abertura) e [ADR 0129](0129-fundo-dos-paineis-com-desfoque-do-windows.md) (duas janelas)

## Contexto

Na primeira abertura de cada painel, a animação saltava; depois normalizava. Medido quadro a quadro, havia duas causas:

1. **Leitura que chega depois.** O painel abre com "Lendo…", e a altura mudava num quadro só quando os dados chegavam. Depois eles ficam guardados.
2. **Relógio que corre durante a montagem.** O WPF conta a animação desde o último quadro. Montar o painel pela primeira vez leva 50 a 100 ms, e o primeiro quadro já aparecia com boa parte do movimento consumida.

## Decisão

1. **`ArriveWithMotion`:** leitura que chega com o painel aberto anima a altura, a partir de onde o movimento estiver.
2. **A mídia é pedida no começo da abertura** e entra no primeiro desenho quando chega a tempo.
3. **Leitura antecipada, uma vez,** depois da primeira entrada: Gravação, AMD e Lojas. São as mesmas leituras que cada painel faria ao ser aberto.
4. **`PaceMotion`:** a barra conta o tempo de cada animação pelos quadros desenhados, com no máximo 24 ms por quadro. Um quadro demorado atrasa o movimento em vez de pular.
5. Duração, curva e estilo das animações não mudaram.

## Descartado

**Reiniciar o relógio do WPF quando ele termina cedo:** dependia de quando o WPF avisa o término.

## Consequências

- Num PC muito carregado, a animação dura um pouco mais, em vez de pular.
- Animação nova deve usar `MotionTo`; reconstrução por leitura, `ArriveWithMotion`.

## Evidências

`tests/FirstVisitVerification.cs`, com as leituras atrasadas de propósito.
