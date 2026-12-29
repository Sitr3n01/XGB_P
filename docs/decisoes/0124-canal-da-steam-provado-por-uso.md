# 0124 — Canal rápido da Steam reconhecido pela assinatura e provado por uso

- **Status:** Aceita; no código público, sem release. Medida pelo autor sobre o Big Picture; sobre um jogo, não.
- **Data:** 2026-12-28
- **Revisa:** o hash fixo da [ADR 0059](0059-despacho-local-da-navegacao-steam.md)
- **Preserva:** a confirmação e o bloqueio das ADRs [0074](0074-transferencia-rapida-do-steam-input-apos-soltar-ps.md) e [0076](0076-versao-1.0.8-confirmacao-steam-e-abertura.md)

## Contexto

O canal rápido só aceitava um `steam.exe` de SHA-256 fixo. Uma atualização da Steam o desligou sem aviso, e a liberação da navegação passou de cerca de 0,35 s para 2,35 s.

## Decisão

1. **Reconhecer pelo que importa:** `steam.exe` com assinatura digital válida da `Valve Corp.` e com os nomes que o canal usa. O arquivo é relido só quando muda, fora da interface.
2. **Provar antes de confiar.** Numa Steam nova, o pedido para soltar o controle vai pelo protocolo. Só a limpeza (`/0`), que pode ser repetida sem risco, estreia o canal. A prova fica em `settings\steam-canal.txt`, por SHA-256.
3. **Falha volta ao caminho lento.** Se um canal provado parar de responder, a prova é esquecida. O pedido de forçar nunca é repetido por outro caminho.
4. **Início e Biblioteca** só usam o canal depois de provado.
5. **Aviso:** a abertura pelo caminho lento registra o motivo, e a Atividade recebe um aviso por motivo.
6. **Seguir a troca do log da Steam:** ela renomeia o log cheio e recomeça outro. Se isso cair no meio da confirmação, a barra lê o fim do antigo e depois o novo. Vale para uma troca por ciclo, com o arquivo reconhecido pela identidade no disco.

## Descartado

**Preparar a janela ao iniciar:** no ensaio, só mostrar a janela oculta ajudava, cerca de 40 ms por inicialização, com o risco de uma janela no modo Xbox, onde o shell esconde a de trás ([ADR 0040](0040-foco-da-barra-e-camada-uiaccess.md)).

## Consequências

- Uma atualização da Steam custa, no máximo, uma abertura no ritmo lento.
- O canal exige a barra como administrador. Sem isso, o aviso diz o motivo.
- É uma comunicação interna da Steam, não documentada. A lista de comandos não mudou.
- **Medido:** 286 a 348 ms em três aberturas sobre o Big Picture, contra 2313 a 2800 ms antes.

## Evidências

`tests/SteamChannelVerification.cs` e `tests/SteamInputVerification.cs`, com canal, arquivos e protocolo substituídos.
