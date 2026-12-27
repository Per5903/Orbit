# Release history

## 1.13.0-preview.5

**Предварительная версия для Windows x64.** Стабильная версия остаётся 1.12.0. Интерфейс на русском языке.

- Сохранённые составы из 2–6 своих карточек с порядком, лидером и игрой. Старая пятёрка остаётся без изменений. Шестое место добавляется вручную.
- GPO поддерживает список точных @ников и переключатели каждого получателя. Ожидающее приглашение блокирует повтор. Автоприём предусмотрен только у выбранных участников от подтверждённого лидера.
- Очередь учитывает недавние пики CPU, свободной памяти и выделений Windows. Появились раздельные времена запуска, прогноз для 6 и 10 окон, остановка при неясной привязке и ручной повтор обычной игры после сбоя.
- АФК работает как 15-минутные напоминания. Удержание персонажа в игре отсутствует.
- Перед откатом нужен отдельный бэкап каталога. Запись из β4 удалит новые именованные составы.

**Пределы проверки.** Протестированы модели очереди, макеты меню GPO в пяти окнах WPF, изолированный WebView2, перенос каталога и интерфейс. Настоящие приватные серверы, отправка и принятие инвайтов в GPO, FPS и нагрузка 5–6 клиентов в игре не проверены. [Правила Roblox](https://en.help.roblox.com/hc/en-us/articles/56300668614548-Third-Party-Programs-and-Your-Roblox-Account) запрещают сторонний мультизапуск на одном устройстве и программы, играющие вместо пользователя. Возможны ограничения аккаунтов.

**English.** Experimental Windows x64 build with a Russian interface, named 2–6 profile groups, individual invite switches, launch and memory diagnostics, guarded recovery and optional AFK reminders. Back up the catalog before downgrading. Saving in β4 drops named rosters. Real GPO compatibility and in-game performance with 5–6 clients are unverified. Roblox prohibits third-party multi-client tools on one device and automated gameplay. Account restrictions are possible. The executables are unsigned.

## 1.13.0-preview.4 (local, unreleased)

- Both executables embed Inter and Inter Display for Cyrillic and Latin text. The account grid now puts the skin, profile state and next game on each card. Selection actions have their own row with a shortcut to group setup.
- A single profile browser toolbar includes history navigation, reload, zoom, resume and game actions. Only an HTTP 429 response shows a 429 warning.
- The optional GPO observer checks one leader and one main account after party formation. It stops on unclear delivery or conflicting state. Manual tracking is available separately. Real GPO compatibility remains unverified.
- Orbit reports that the game is unavailable without speculating about the account. The GPO message mentions possible maintenance. The queue stays stopped until the user acts.

Обновлены карточки аккаунтов и панель сайта. В обе версии приложения встроены шрифты Inter и Inter Display. Из выбранных карточек можно сразу составить группу. Добавлены ручные отметки приглашений и экспериментальный возврат одной основы в пати после подтверждённого выхода. Проверено на локальной модели меню.

Если Roblox возвращает Title-Unavailable, Orbit сообщает о недоступности игры. Для GPO подсказка упоминает возможное обновление. Автоматических повторов нет.

## 1.13.0-preview.3 (local, unreleased)

- Added a Grand Piece Online shortcut and a distinct message when Roblox marks the selected game unavailable.
- Check both the Player executable and companion library before launch. If the registered installation fails, only one unambiguous verified alternative may be used. No protocol registration changes.
- Check a single GPO menu without a server code. The check is restricted to a confirmed client launched from a profile card by this instance of Orbit.
- Report why a menu cannot be read. The group queue stops on unsupported controls before starting the next client.
- Exercise 102 steps against five local WPF windows in the full test suite. An in-memory test target checks 34 intended actions without sending input to Roblox.

Добавлены быстрый выбор Grand Piece Online, проверка подписей EXE и DLL клиента и отдельное сообщение о недоступной игре. Проверить доступность меню GPO теперь можно на одном подключённом клиенте. Проверка не вводит код и не отправляет приглашения. [Инструкция](docs/party.md).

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
