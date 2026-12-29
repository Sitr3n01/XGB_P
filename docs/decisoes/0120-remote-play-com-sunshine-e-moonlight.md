# 0120 — Remote Play com Sunshine (host) e Moonlight (cliente)

- **Status:** Aceita; no código público, sem release. Testada pelo autor com um celular; matriz física incompleta.
- **Data:** 2026-12-28
- **Revisada por:** [ADR 0121](0121-sessao-do-sunshine-pelas-portas-udp.md) e [ADR 0123](0123-barra-pelo-controle-do-aparelho.md)
- **Guia:** [Remote Play](../guias/remote-play.md)

## Contexto

Jogar no PC a partir de outro aparelho da casa, com o XGB_P como painel de controle. Vídeo, áudio e entrada ficam com programas que já existem e já são mantidos. A integração foi escrita contra o código-fonte oficial do Sunshine `v2026.914.233613`.

## Decisão

1. **Sunshine como host e Moonlight como cliente.** O XGB_P não transmite, não embute vídeo e não distribui nem instala binários de terceiros. O contrato `IRemotePlayProvider` deixa espaço para outros hosts.
2. **Opt-in.** Com a integração desligada (padrão), nada do Sunshine é lido.
3. **Leitura sem senha:** registro e serviço do Windows, processo, portas em escuta e `GET /serverinfo` no próprio PC, o mesmo pedido que todo cliente Moonlight faz antes de parear.
4. **Sem a API administrativa.** Ela exige a senha do Sunshine, que permite cadastrar comandos executados no PC, e não diria quem está conectado.
5. **Pareamento e administração pelas páginas oficiais**, no navegador. O PIN e a senha nunca passam pela barra.
6. **Iniciar o host só pelo atalho oficial**, com confirmação e foco em Cancelar. O executável vem do caminho do serviço, em HKLM. Uma pasta salva nas preferências serve só para leitura e nunca é executada, porque a barra pode rodar como administrador.
7. **O Sunshine é o único dono da tela.** A barra lê a resolução e as opções `dd_*` e avisa quando o perfil não combina. Não escreve no `sunshine.conf`.
8. **Perfis são referência.** Quem escolhe resolução, FPS, codec e bitrate é o Moonlight, e nenhum valor desejado aparece como negociado.

## Contrato de verdade

| Observado | O que o painel afirma | O que não afirma |
|---|---|---|
| Pasta ou serviço encontrado | Instalado, parado ou iniciando | Pronto |
| Porta em escuta sem resposta válida | Não confirmado; indisponível só na segunda falha seguida | Pronto |
| `/serverinfo` válido | Pronto e codecs anunciados | Pareado, conectado |
| `SUNSHINE_SERVER_BUSY` | Há um aplicativo aberto pelo Sunshine | Que alguém está assistindo |
| Perfil salvo | Cadastro local | Pareado ou conectado |
| Latência, perda, quadros | Não disponível; ver o overlay do Moonlight | Qualquer número |

## Consequências

- Fechar a barra ou desligar a integração não encerra o Sunshine nem jogos.
- O custo é uma leitura a cada 5 s, só com o painel aberto, com prazo e no máximo uma em andamento.
- "Pronto" depende do protocolo que o Moonlight usa, não de uma API documentada. Se ele mudar, o painel mostra "Resposta não reconhecida" em vez de adivinhar.
- Fora do escopo: rede externa, UPnP, firewall, roteador, HDR, tela virtual, Steam Remote Play e Parsec.

## Evidências

`tests/RemotePlayVerification.cs` e `tests/RemotePlayUiVerification.cs`, com Sunshine, rede e serviço substituídos. `--verify-remoteplay-live` lê o estado real sem alterar nada.
