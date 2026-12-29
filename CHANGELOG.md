# Changelog

All notable changes to XGB_P are documented here. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the project uses [Semantic Versioning](https://semver.org/). Each entry links the decision record (ADR, in Portuguese) that explains it.

## [Unreleased]

### Added

- Optional Remote Play panel for a Sunshine host and Moonlight clients: read-only host status, network addresses, device profiles, links to the official pairing pages and a result you record yourself. It is off by default, installs nothing and never sees the Sunshine password or PIN ([guide](docs/guias/remote-play.md), ADRs [0120](docs/decisoes/0120-remote-play-com-sunshine-e-moonlight.md)–[0122](docs/decisoes/0122-tela-por-aparelho-pelo-sunshine.md)).
- Opening the bar from the controller connected to the phone, off by default and only while a Sunshine session is proven from process ownership and ports ([ADR 0123](docs/decisoes/0123-barra-pelo-controle-do-aparelho.md)).
- Settings → Display: resolution, refresh rate and display mode (PC only, duplicate, extend, second screen only). Every change reverts by itself after 20 seconds unless confirmed ([ADR 0127](docs/decisoes/0127-tela-nas-configuracoes.md)).
- Panel background: neutral acrylic, theme color, dark theme color (default) or solid, drawn by the Windows compositor, with a solid fallback. The accent outline can be turned off (ADRs [0128](docs/decisoes/0128-cor-do-windows-nos-paineis.md)–[0129](docs/decisoes/0129-fundo-dos-paineis-com-desfoque-do-windows.md)).
- Media source arrow: with two or more players, an arrow or Square switches the source ([ADR 0130](docs/decisoes/0130-fonte-da-midia-com-seta.md)).
- The Windows touch keyboard is closed when it opens over a tracked game. On by default, with a switch in Settings ([ADR 0125](docs/decisoes/0125-fechar-o-teclado-do-windows-nos-jogos.md)).

### Changed

- "Use the bar on the desktop" now covers PS, Win+G and the tray. The setting keeps its stored value, so whoever had Win+G on also gets PS ([ADR 0119](docs/decisoes/0119-barra-no-desktop-pelo-ps.md)).
- Rows in Settings, Power, Sound, Recording and Performance share one height, padding and font size, and rows that open another program end with ↗ ([ADR 0131](docs/decisoes/0131-espacos-das-configuracoes.md)).
- The READMEs and the roadmap now report the GitHub CI as passing on `main` since the 3.0.0 merge on November 13, 2026, replacing the note about the 2.1.0 failure, and the roadmap no longer says the port is unpublished.

### Fixed

- The fast Steam channel stopped working after a Steam update, because it required one exact file hash. It now checks Valve's signature and proves the channel by use: 286–348 ms over Big Picture against 2,313–2,800 ms ([ADR 0124](docs/decisoes/0124-canal-da-steam-provado-por-uso.md)).
- A game that minimizes itself when the bar takes focus on the desktop returns behind the bar and is restored on close. Rehearsed with test windows only ([ADR 0126](docs/decisoes/0126-jogo-que-se-minimiza-ao-abrir-a-barra.md)).
- The media player stuck to one app because the session Windows reports as current was never recognized ([ADR 0130](docs/decisoes/0130-fonte-da-midia-com-seta.md)).
- The first visit to a panel no longer jumps: data that arrives late animates the height, and a slow frame delays the motion instead of skipping it ([ADR 0132](docs/decisoes/0132-primeira-visita-sem-salto.md)).
- Automated tests never draw the bar on the visible screen.

## [3.1.0] — Unreleased

### Added

- Xbox and Game Pass games: installed packages with a `MicrosoftGame.config` join the catalog, the open games and the recent games, and launch through `shell:AppsFolder`, through Explorer when the bar is elevated. Read-only, without the package installation API ([ADR 0117](docs/decisoes/0117-jogos-do-xbox-no-catalogo.md)).
- Mouse on sliders: the whole slider height takes a click, which jumps to the point, plus drag and the wheel. Over a scrolling list, only a slider already clicked takes the wheel. AMD sends the value after release ([ADR 0116](docs/decisoes/0116-mouse-nos-sliders.md)).

### Fixed

- Returning to a game no longer needs a mouse click before it takes input. An accepted foreground request is given up to 150 ms to land before the thread-input fallback; combining the pending request with the fallback left the target in front without an active window. After each hand-off the bar checks the target thread for an active window and restores input focus once ([ADR 0115](docs/decisoes/0115-entrega-do-foco-de-entrada-ao-jogo.md)).
- The log records a missing DualSense once per absence instead of every 2 s.

## [3.0.0] — Unreleased

### Added

- Program search from Home, with Start menu indexing, a controller keyboard, ranked results and launch options ([ADR 0096](docs/decisoes/0096-pesquisa-de-programas-pelo-acesso-rapido.md)).
- Logitech LIGHTSPEED battery from read-only requests to the local G HUB agent, alongside Bluetooth batteries ([ADR 0106](docs/decisoes/0106-bateria-de-fones-pelo-g-hub.md)).
- Live microphone mute status, updates in Sound/Recording and a warning when recording without voice ([ADR 0107](docs/decisoes/0107-microfone-mudo-sincronizado-com-o-dsx.md)).
- Optional Samsung Tizen TV integration: local configuration import, DPAPI credentials, manual power commands, screen confirmation and opt-in suspend/resume, topology and HDR rules. Automation starts disabled; physical TV validation is pending (ADRs 0110–0111).
- PS wake readiness, user-run reversible Bluetooth policy scripts, and a per-resume CycleId journal. A PS observed after resume is correlation, never proof of physical cause (ADRs 0102, 0114).

### Changed

- Home now orders open games before quick access: four icon-only rectangles and six squares, followed by centered open apps, recent games and media (ADRs 0097–0099, 0105).
- One executable supports a lateral rail or the original panel title with a next arrow. Settings applies and saves the choice immediately (ADRs 0103–0104, 0112).
- More global AMD settings, aligned controls, floating selectors, delayed slider submission and routine successes confined to history (ADRs 0100, 0109).
- Manual keyboard over a catalogued game now focuses a local composition field, returns focus and sends text on Menu; Circle cancels ([ADR 0101](docs/decisoes/0101-teclado-sobre-jogos-compor-e-enviar.md)).
- DualSense status uses the approved SVG and 0.35 DIP stroke. Controllercons artwork keeps its OFL-1.1 license, included in source and release archives (ADRs 0108, 0113).
- Settings are grouped by Connections, Display, Controller, Keyboard, Interface, Activation, Xbox mode, Startup, System and About; the version comes from the assembly ([ADR 0112](docs/decisoes/0112-trilho-lateral-como-opcao-e-ordem-das-configuracoes.md)).
- Public source targets 3.0.0 while keeping product/test builds separate, existing CI and ratchet limits. No GitHub release has been published by this update.
- READMEs rewritten for 3.0.0, with a new social preview and screenshots rendered by the 3.0.0 test build from fixture data, replacing the 2.1.0 ones. The README now says no release exists yet and records the failing GitHub CI check instead of claiming a passing build ([image sources](docs/images/README.md)).

### Also included since 2.1.0

- **Hide the taskbar in the Xbox mode.** Taskbars that stay registered as an app bar while the Xbox mode hides them (for example Start11's) left desktop apps short of the full screen. On a confirmed Xbox mode the bar turns on the Windows taskbar auto-hide through the public app bar API and turns it off again on the desktop. It only undoes what it did: an auto-hide you already had stays, and turning it off yourself during the Xbox mode wins. A local marker undoes the change after a crash. Settings → MODO XBOX → *Ocultar a barra de tarefas*, on by default ([ADR 0091](docs/decisoes/0091-barra-de-tarefas-oculta-no-modo-xbox.md)).
- **Lower the focused app while the bar is open.** Opening the bar halves the mixer volume of the game or app in front (all processes of a game, plus sessions of the same executable) with a short ramp, and closing it restores the level. A change made in the mixer while the bar is open is kept. Windows remembers per-app volume, so a journal restores an app that closed, or a bar that crashed, while the level was lowered. Settings → *Abaixar o som do app ao abrir*, on by default ([ADR 0092](docs/decisoes/0092-volume-do-app-em-foco-ao-abrir.md)).
- **Bluetooth headset battery.** Headsets that report their level to Windows over Hands-Free show a headset icon and battery in the status strip and the level in Connections → Bluetooth devices. The value is read from the device property Windows keeps; nothing is sent to the headset. Only connected headsets are shown, because Windows keeps the last level after a disconnect ([ADR 0094](docs/decisoes/0094-bateria-de-fones-bluetooth.md)).
- **Status strip over the Big Picture.** The Big Picture already shows its own clock in the same corner as the bar's status strip. When the bar opens with any Big Picture screen in front, it hides its own clock and moves network and battery next to the panel title. Over a game or a desktop app, the strip stays in the corner with the clock ([ADR 0093](docs/decisoes/0093-status-ao-lado-do-painel-nas-telas-steam.md)).

### Fixed

- **Fixture suites no longer depend on the screen.** Windows limits a window to the screen, so on a screen smaller than the 1920 × 1080 the suites ask for, the bar was laid out smaller and the GitHub CI failed with "player deve caber na Home sem rolagem". The test build now raises that limit through `WM_GETMINMAXINFO` and starts at 1920 × 1080; a new check confirms the window reaches 1920 × 1080 and 3840 × 2160. The Steam Input suite also depended on the Windows animation setting and now forces it on, like the other motion suites. `XGB_P.exe` is unchanged ([port report](docs/atualizacao-publica-2026-11-08.md#ci-no-github-tela-do-runner)).
- **Back to Home after a slow exit.** A game that took a couple of seconds to quit stayed listed without a path or creation time while it was exiting. The return to the Big Picture Home took that copy for another open game and cancelled. The exiting copy of the same game no longer counts as another game, for the return, the exit confirmation, an exit from the game's own menu and *Fechar jogo e iniciar* ([ADR 0090](docs/decisoes/0090-jogo-em-encerramento-nao-e-outro-jogo.md)).
- **Games started by a launcher.** An external Steam shortcut whose target starts the game as a child process (such as a frame rate unlocker) adopts the unclaimed children of the target, so the game's window, focus, pause and close work without a manual mapping ([ADR 0089](docs/decisoes/0089-jogo-filho-do-lancador-de-atalho.md)).

## [2.1.0] — 2026-11-04

First public release. The application behaves exactly like 2.0.2; this version changes how it is built, verified and shipped.

### Changed

- **The shipped executable carries no test code.** `XGB_P.exe` is compiled from `src/` only and rejects every `--verify*` and `--inspect-motion` argument with exit code 2. The verification suites build into a separate `XGB_P.Tests.exe` from the same sources plus `tests/` and the `XGB_VERIFY` symbol. The executable went from 1,288 KB to 718 KB.
- **Repository layout.** The application moved from `tools/design-preview` to `src/app`, the libraries from `lib` to `src/lib`, and the verification suites to `tests/`.
- **Quality policy v2.** Line width is capped at 160 characters for new code, with the existing long lines recorded per file as a ratchet that can only go down. File length caps were tightened to the current sizes. The static checks are shared by the local gate and CI and also reject tracked binaries, certificates, sound files and Microsoft package identities.
- **Release package.** The ZIP now holds only `XGB_P.exe`, `LEIA-ME.md`, `LICENSE.txt` and `NOTICE.txt`, with a `SHA256SUMS.txt` beside it. Verification reports stay with the local candidate.

### Added

- GitHub Actions: CI on Windows (static checks, both builds, fixture suites, product refusal of test modes), Gitleaks over the full history, CodeQL for C# and workflows, and a tag-driven release with build provenance attestation. All actions are pinned by commit SHA and kept current by Dependabot.
- Apache-2.0 license, NOTICE with third-party products and trademarks, security policy, contributing guide, code of conduct, issue and pull request templates.
- English and Portuguese READMEs, installation and development guides, and a consolidated architecture, requirements and roadmap.

### Removed

- From the public tree: the local activation bridge and its install scripts, reverse-engineering notes and tools, the script that downloaded interface sounds, raw evidence and session logs. They remain in the author's private archive ([ADR 0002](docs/decisoes/0002-identidade-do-pacote-da-game-bar.md)).
- `scripts/validar-design.ps1` and the `XgbDesignPreview.exe` build name. Use `scripts/compilar-xgb.ps1`.

## [2.0.2] — 2026-11-01

### Fixed

- The virtual keyboard opened by itself on the desktop. Automatic opening now reads the Xbox mode at that moment and fails closed, waits 3 s after entering the Xbox mode, and ignores a field that already had focus on the desktop ([ADR 0087](docs/decisoes/0087-teclado-automatico-so-com-modo-xbox-estavel.md)).

## [2.0.0] — 2026-10-29

### Added

- **Recording panel:** Radeon ReLive instant replay, screenshot, recording, GIF and in-game replay through AMD's command tool, the Windows microphone, and the latest captures with thumbnails ([ADR 0081](docs/decisoes/0081-aba-amd-captura-pelo-relive.md)).
- **AMD panel:** global graphics settings through ADLX, re-read after every change ([ADR 0082](docs/decisoes/0082-painel-amd-ajustes-pelo-adlx.md)).
- **Activity history** in Settings, seven days or 300 entries; Home shows only errors, warnings and long waits ([ADR 0078](docs/decisoes/0078-historico-de-acoes-e-inicio-so-critico.md)).
- **Xbox emulation in DSX:** the virtual Xbox 360 Guide counts as PS, and a button icon option (Automatic, PlayStation, Xbox) ([ADR 0080](docs/decisoes/0080-emulacao-xbox-guia-xinput-e-icones.md)).

### Changed

- DSX is restored from the tray instead of starting a second instance, which could close the running one ([ADR 0079](docs/decisoes/0079-dsx-pela-bandeja-sem-segunda-instancia.md)).
- Recording icons, rail order Sound → Recording → Performance → AMD, and Windows-style toggles with confirmed state ([ADR 0083](docs/decisoes/0083-icones-gravacao-ordem-do-trilho-e-interruptores.md)).
- Photos opened from the Recording panel in the Xbox mode are maximized ([ADR 0084](docs/decisoes/0084-miniaturas-e-fotos-no-modo-xbox.md)).

### Fixed

- Capture thumbnails were upside down ([ADR 0084](docs/decisoes/0084-miniaturas-e-fotos-no-modo-xbox.md)).
- Confirming on a mixer slider muted the app; mute is now only on its own button ([ADR 0085](docs/decisoes/0085-slider-do-mixer-sem-mute.md)).

## [1.0.8] — 2026-10-29

- Steam focus confirmation separated from profile loading; the PS return waits for the last button release; animated exit restored ([ADR 0076](docs/decisoes/0076-versao-1.0.8-confirmacao-steam-e-abertura.md), [ADR 0077](docs/decisoes/0077-fechamento-ps-e-final-da-sprint-1.0.8.md)).

## [1.0.7] — 2026-10-29

- Faster Steam Input hand-off after the PS release, without lowering the confirmation bar ([ADR 0074](docs/decisoes/0074-transferencia-rapida-do-steam-input-apos-soltar-ps.md)).

## [1.0.6] — 2026-10-28

- A new game waits for Steam to end the previous game's session, not just for its process to exit ([ADR 0072](docs/decisoes/0072-aguardar-encerramento-da-sessao-steam.md)).

## [1.0.5] — 2026-10-28

- Starting a game with another one open asks *Close game and start* or *Cancel*; closing the last game returns to the Big Picture Home ([ADR 0070](docs/decisoes/0070-fechar-antes-de-iniciar-e-retorno-ao-inicio.md)).

## [1.0.4] — 2026-10-28

- The second game opens after Big Picture is brought forward, and focus goes to a game only after the button is released ([ADR 0068](docs/decisoes/0068-abertura-pelo-big-picture-e-foco-apos-soltar.md)).

## [1.0.3] — 2026-10-28

- PS is protected over every Steam-managed game, including non-Steam shortcuts ([ADR 0066](docs/decisoes/0066-ps-protegido-em-jogos-geridos-pela-steam.md)).

## [1.0.2] — 2026-10-27

- Every open game in *Back to game*, current first; recent games exclude open ones; transitions between games wait for Steam and a stable window ([ADR 0063](docs/decisoes/0063-transicao-e-retorno-entre-jogos.md), [ADR 0064](docs/decisoes/0064-jogos-abertos-no-grupo-voltar-ao-jogo.md)).

## [1.0.1] — 2026-10-27

- First versioned build: placeholder UI removed from the normal flow, real power actions behind confirmation, persisted reduced motion ([ADR 0062](docs/decisoes/0062-preparacao-da-versao-1.0.1.md)).

## Before 1.0.1

Design preview and feature development, 2026-10-23 to 2026-10-27: ADRs [0001](docs/decisoes/0001-nao-modificar-binarios-microsoft.md) to [0061](docs/decisoes/0061-som-continuo-na-navegacao-do-trilho.md).

[Unreleased]: https://github.com/Sitr3n01/XGB_P/compare/v2.1.0...HEAD
[2.1.0]: https://github.com/Sitr3n01/XGB_P/releases/tag/v2.1.0
