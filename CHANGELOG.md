# Release history

## 1.13.0-preview.2 (local, unreleased)

- Added an opt-in experimental Windows UI Automation path for private server entry and party invitations. It requires exact controls, explicit role labels and shared room IDs. Compatibility with the live GPO client is unknown.
- Added a read-only menu check before the next Player, a stop control, and optional per-run usernames that leave saved labels unchanged.
- Added isolated WPF discovery checks, a mock action target and synthetic five-player flow tests. No real GPO interaction or FPS measurements.

В GPO появился экспериментальный режим «Вход + пати». Если Windows не видит меню лидера, очередь остановится перед запуском остальных профилей. Работа в самой GPO не подтверждена. [Условия и ограничения](docs/party.md).

## 1.13.0-preview.1 (local, unreleased)

- Added an experimental queue for two through five selected profiles with a clean start, a leader, a shared Roblox invitation option and a guided GPO menu.
- Added separate manual world and party checks, temporary code handling and a local invitation list. The assistant does not submit the GPO code or send invitations.
- Share one process counter sample across the dashboard, RAM details and benchmark. Keep independent CPU histories.
- Stop on ambiguous launches, changed membership or sign-in limits. Protect the active window and the leader from temporary group settings.
- No live five-player GPO validation. Read the [rules and limitations](docs/party.md#english) before use.

В этой сборке есть очередь на 2–5 профилей, выбор лидера, общая ссылка и подсказки для GPO. Сервер и пати подтверждаются в игре вручную. Замер нагрузки пяти клиентов в GPO пока не проводился. [Подробнее](docs/party.md).

## 1.12.0

First public Windows x64 release.

- A dark title bar, a new Orbit mark, six main sections and a first-run screen. Screen fitting, keyboard shortcuts and layout checks cover common Windows scaling settings.
- Local profiles, optional public thumbnails, favorites, groups and a game library. Sign in through Roblox. A five-slot shortlist starts a selected profile individually.
- Manual goals and daily check-ins, reversible group edits, session statistics and numeric CSV export.
- Single-client launch guards including existing background Player processes. The launcher checks the local installation and publisher. A busy client is left running.
- Observation-only defaults, optional background CPU and memory controls, game-window sizing and an in-game comparison. The app can pause idle site pages and release hidden UI views.
- Existing catalogs keep their settings. New installations start with limits based on RAM and logical processor count. A validated backup can be restored after confirmation.
- An isolated demo, offline regression suite, local WebView2 fixture, pinned SDK restore and release checksums.

### Known limits

The interface is in Russian. This build targets Windows x64. Orbit binaries are unsigned. Roblox website and client changes may affect sign-in, Play or recognition of a connected game. The username on a card is a local label. Verify the signed-in identity on the site. No simultaneous client launch or gameplay automation is provided.
