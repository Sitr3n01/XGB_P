# 0125 — Fechar o teclado do Windows quando ele abre num jogo

- **Status:** Aceita; no código público, sem release. Não testada num jogo real.
- **Data:** 2026-12-29
- **Relacionadas:** [ADR 0052](0052-teclado-virtual.md) (teclado do XGB_P), [ADR 0101](0101-teclado-sobre-jogos-compor-e-enviar.md) (teclado sobre jogos)

## Contexto

Em jogos, principalmente do Xbox, escolher um campo de texto pode abrir o teclado virtual do Windows, mesmo com teclado físico. Quem decide é o shell, e o pedido explícito de um programa abre o teclado sem respeitar a opção do Windows.

## Decisão

1. **Fechar em vez de impedir.** Impedir exigiria mexer no shell, num serviço ou em valores não documentados do registro.
2. **Só sobre jogos:** a janela da frente precisa ser de um jogo aberto que a barra acompanha, pela identidade do processo, e a barra precisa estar fechada.
3. **Opção** em Configurações → TECLADO VIRTUAL → **Fechar teclado do Windows no jogo**, ligada de fábrica. O vigia só existe com a opção ligada e um jogo aberto.
4. **Alternar com cuidado.** O Windows só oferece "alternar" (`ITipInvocation::Toggle`), que abriria um teclado fechado. Cada pedido exige uma leitura positiva feita na hora (`IFrameworkInputPane::Location`), com no máximo dois pedidos.
5. **Jogo insistente:** depois de 4 fechamentos em 15 s, ou de uma falha, a barra para por 1 minuto naquele jogo e avisa.
6. **Registro** do programa da frente a cada aparição, sem título de janela e sem texto digitado.

## Descartado

- **`SC_CLOSE` na janela do auxiliar:** encerrou o processo `TabTip`, que não voltou sozinho.
- **Parar o serviço de entrada de texto:** quebra a digitação em partes do Windows.

## Consequências

- O teclado ainda aparece por um instante.
- Um jogo pode tratar o fechamento como "cancelar" e sair do campo de texto.
- Se o jogo mostrar o texto numa janela de outro programa, a barra não fecha o teclado.

## Evidências

`tests/SystemKeyboardVerification.cs`, com leitura e pedido substituídos.
