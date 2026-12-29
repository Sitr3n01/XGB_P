# Roadmap — XGB_P V.3.1.0

## Situação

Os fontes da candidata 3.1.0 incorporam as mudanças até 25/11 (jogos do Xbox, foco do teclado ao voltar ao jogo e mouse nos sliders), preservando a estrutura pública. O código de dezembro (ADRs [0119](decisoes/0119-barra-no-desktop-pelo-ps.md) a [0132](decisoes/0132-primeira-visita-sem-salto.md)) entrou depois, sem mudar o número da versão. O porte da 3.0.0 incorporou as mudanças até 08/11. O porte está no `main` do GitHub desde 13/11 (PR #2), sem release publicada. [Comparação, limites e validação](atualizacao-publica-2026-11-08.md). Aprovação final depende da matriz física.

| Etapa | Estado |
|---|---|
| Recursos da barra (Início, Programas, Biblioteca, Som, Gravação, Desempenho, AMD, Configurações, Controle e energia, teclado) e integrações opcionais (G HUB, TV Samsung, despertar pelo PS, Remote Play) | Implementados |
| Gate automático (CI, substitutos, recibos, catracas) | Resultado do porte no relatório da atualização |
| CI pública (build, verificações estáticas, suítes com dados de teste, Gitleaks, CodeQL) | Aprovada no `main` desde 13/11 (build, verificações estáticas e suítes, Gitleaks e CodeQL). As falhas de 04/11 e 09/11 vinham da tela e das animações do runner e foram corrigidas na build de testes ([relatório do porte](atualizacao-publica-2026-11-08.md#ci-no-github-tela-do-runner)) |
| Matriz física no modo Xbox | Pendente |
| Aprovação da versão | Pendente da matriz física |

## Pendente antes da aprovação

1. **Matriz física**, registrando APROVADO, FALHOU ou NÃO TESTADO por caso ([roteiro](guias/primeiros-testes-lancamento.md)):
   - abrir e fechar pelo PS no modo Xbox, com Steam e DSX, sobre jogos reais;
   - trocar de jogo e fechar o ativo e o de fundo, conferindo a ordem dos eventos da sessão Steam;
   - teclado virtual entrando no modo Xbox com um campo já em foco no desktop (não deve abrir) e num campo novo já no modo Xbox (deve abrir);
   - Gravação com uma captura real, foto aberta no Fotos, ajustes AMD num jogo sem perfil próprio, slider do mixer, DSX pela bandeja e emulação Xbox;
   - áudio, bateria do controle, TV e DPI;
   - fundo com desfoque sobre um jogo e no modo Xbox;
   - teclado do Windows aberto por um jogo, e jogo que se minimiza ao abrir a barra no desktop;
   - volta automática da tela, **Manter** e a segunda tela;
   - Remote Play dentro de um jogo, com os dois controles ligados, com queda de conexão e numa TV.
2. **Energia real:** suspender e retomar, reiniciar e desligar, quando for possível interromper o PC. O gate nunca dispara esses efeitos.
3. **Sessão longa** na build final, com jogo em uso real e controle físico.

Além da matriz anterior, testar pesquisa de programas, teclado manual sobre jogos, G HUB ligado/desligado/carregando, mudo no DSX, trilho persistido, TV local e retomadas PS/teclado/Unknown. TV real e energia física não foram ensaiadas neste porte.

**CI no GitHub: resolvida em 13/11.** A execução do merge do PR #2 no `main` (`9ceaddf`) aprovou build, verificações estáticas, suítes com dados de teste e Gitleaks; o CodeQL também passou. Histórico da falha: Na execução de 04/11 (`main` na 2.1.0) e na do PR do Dependabot em 09/11, a suíte com dados de teste falhou em "player deve caber na Home sem rolagem" (`tests/MediaPlayerVerification.cs`). Causa: as suítes pedem uma janela de 1920 × 1080, mas o Windows limita a janela à tela (o WPF devolve tela + 20 px), e a cena é recalculada pelo tamanho real; numa tela menor a barra encolhe e a Home rola. Na máquina do autor (1920 × 1080) o pedido cabia por pouco. Em 13/11, a build de testes passou a elevar o limite pelo `WM_GETMINMAXINFO` e a começar em 1920 × 1080 (`tests/VerificationScene.cs`); o produto continua cobrindo o monitor principal. Uma asserção nova confere que a janela chega a 3840 × 2160 numa tela de 1080p. Na primeira execução do PR #2 apareceu uma segunda dependência: a suíte do Steam Input dependia das animações do Windows estarem ligadas. Ela também foi corrigida e reproduzida localmente. Detalhes e a reprodução local no [relatório do porte](atualizacao-publica-2026-11-08.md#ci-no-github-tela-do-runner).

## Melhorias planejadas

- **Compilador com builds reprodutíveis.** O `csc` do .NET Framework (C# 5) não tem `/deterministic`; cada build sai com hash diferente. Migrar para o compilador Roslyn com `/langversion:5`, `/deterministic` e `/pathmap` depois da validação física, para não trocar compilador e estrutura na mesma versão. Até lá, a integridade da release vem do `SHA256SUMS.txt` e do atestado de proveniência.
- **Assinatura de código** do executável, para remover o aviso do SmartScreen.
- **Reduzir a dívida de largura de linha** registrada em `quality/policy.json` (limites por arquivo, sem ampliar os tetos) e os cinco arquivos acima de 500 linhas.
- **Cobertura medida** de linhas e ramificações; hoje o gate não mede cobertura.
- **Mover para `tests/`** as verificações que ainda vivem em arquivos de `src/app` sob `#if XGB_VERIFY`.

## Fora do escopo

- Instalador e atualização automática.
- Distribuir ou documentar a ponte de ativação por Win+G ([ADR 0002](decisoes/0002-identidade-do-pacote-da-game-bar.md)).
- Ajustes da AMD por jogo: a [investigação de leitura](referencia/amd-perfis-por-jogo-2026-10-29.md) está registrada, mas a implementação foi suspensa pelo autor.
- Suporte a controles além do DualSense lido pelo HID e do controle Xbox virtual do DSX.
