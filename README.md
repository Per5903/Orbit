# Orbit

**1.13.0-preview.4** · [Мультизапуск и GPO](docs/party.md) · [Group preview and limits](docs/party.md#english)

В **Аккаунтах** отметьте 2–5 карточек и нажмите **Мультизапуск** для настройки группы. Подпись «Запуск» показывает игру для следующего запуска. Историю посещений она не ведёт. В окне сайта доступны навигация, масштаб и общая пауза. **Возвращать основу в пати** в GPO работает в экспериментальном режиме и требует доступного меню. Совместимость с игрой пока не подтверждена.

В этой версии можно выбрать Grand Piece Online из карточки и проверить меню на одном клиенте. Orbit проверяет подписи Player EXE и DLL. Если зарегистрированный Player не прошёл проверку, Orbit выберет другую установку только при наличии ровно одной проверенной альтернативы. Реестр Windows не меняется.

Select 2–5 cards and choose **Мультизапуск** to prepare a group. The game beside **Запуск** is the next launch destination. The profile browser has navigation and zoom controls. Optional party restoration targets one member and depends on accessible game controls. It has only been tested on simulated windows.

This preview adds a single-client menu check and a Grand Piece Online shortcut. It verifies both Player files and requires a unique verified alternative if the registered installation fails validation. It leaves Windows protocol settings unchanged.

Здесь находится экспериментальная версия. Ссылка ниже ведёт на стабильную 1.12.0. / This source tree contains a preview. The download below is for stable 1.12.0.

**Менеджер профилей Roblox для Windows x64** · Русский интерфейс · [English guide](#english-guide)

[Скачать Orbit 1.12.0 для Windows](https://github.com/Per5903/Orbit/releases/download/v1.12.0/Orbit-1.12.0-Windows-x64.zip) · [Все релизы и контрольные суммы](https://github.com/Per5903/Orbit/releases) · [Сообщить об ошибке](https://github.com/Per5903/Orbit/issues)

> [!WARNING]
> [Правила Roblox](https://en.help.roblox.com/hc/en-us/articles/56300668614548-Third-Party-Programs-and-Your-Roblox-Account) запрещают сторонним программам запускать несколько игровых клиентов на одном устройстве и играть за пользователя. Roblox может заблокировать запуск программы или ограничить доступ к аккаунтам. В стабильной версии Orbit 1.12.0 запускается один клиент. Экспериментальная работа над группами из пяти профилей в этот релиз не входит.
>
> [Roblox rules](https://en.help.roblox.com/hc/en-us/articles/56300668614548-Third-Party-Programs-and-Your-Roblox-Account) prohibit third-party tools from running multiple clients on one device or playing on your behalf. This can lead to blocked launches or account restrictions. The stable 1.12.0 release starts one client. Experimental group features are separate.

Соберите свои профили и игры в одном окне. Orbit помогает переходить к игре через официальный Roblox Player, отслеживать личные задачи и измерять нагрузку во время игры. Приложение работает локально. Отдельная регистрация в Orbit не нужна.

![Карточки вымышленных профилей в Orbit](docs/accounts.png)

![Панель сайта Roblox с управлением масштабом и запуском игры](docs/profile-browser.png)

## Начало работы

1. Распакуйте **все файлы** архива для Windows в отдельную папку. Для обновления сначала закройте старую версию Orbit. Оставьте прежний каталог данных на месте.
2. Запустите **Orbit.exe**. Для предварительного просмотра откройте PowerShell в распакованной папке и выполните `.\Orbit.exe --demo`. Демо использует вымышленные профили и отключает вход и запуск игры.
3. Нажмите **Добавить аккаунт**, введите ник и нажмите **Войти** в карточке. Данные для входа вводите только на сайте Roblox. Убедитесь, что в открытой сессии именно нужный аккаунт. Закройте страницу сайта после входа.
4. В **Играх** выберите игру и профиль. В карточке стрелка возле **Играть** позволяет указать ссылку или Place ID. Вход, CAPTCHA и заявки в друзья подтверждаются на самом сайте.
5. Если нужно сменить аккаунт, закройте текущую игру и проверьте трей Windows. Обычный запуск из карточки требует свободного Player. Для группы в предварительной версии используйте **Ферма → Мультизапуск**. Существующее окно не переподключается запуском из другой карточки.

**Требования** включают 64-разрядную Windows 10 или 11 и [.NET Framework 4.8](https://dotnet.microsoft.com/en-us/download/dotnet-framework/net48) либо новее. Для входа нужен [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/en-us/microsoft-edge/webview2/), для игры потребуется [Roblox Player](https://www.roblox.com/download). Выбирайте обычный настольный клиент Roblox. Доступность отдельных функций зависит от версии Windows, процессора и настроек сайта Roblox.

**Orbit-Quick.exe** запрашивает запуск свободного Player с текущим входом приложения до загрузки интерфейса Orbit. Для выбора профиля в каталоге используйте обычный Orbit.exe. Сборки Orbit без цифровой подписи. [Порядок проверки SHA-256](#verify-a-download) приведён ниже.

## Интерфейс

| Раздел | Возможности |
| --- | --- |
| Обзор | Избранные карточки, текущая нагрузка и переход к игре |
| Аккаунты | Сетка, список, избранное, группы, поиск по нику и заметкам, необязательные скины |
| Игры | Библиотека мест, запуск с выбранным профилем, страницы друзей и приглашений |
| Ферма | Личные задачи, счётчики, ежедневные отметки, отмена последней правки и пять ярлыков для выбора профиля |
| Окна Player | Разрешения на управление, размер окна, приоритет фона и сравнение режимов |
| Нагрузка | Наблюдение за CPU и памятью, мини-окно, тест игры, история и CSV |

[Обзор](docs/overview.png) · [Задачи](docs/tasks.png) · [Быстрый доступ](docs/shortlist.png) · [Первый запуск](docs/welcome.png)

Сочетания **Ctrl+1**, **Ctrl+2**, **Ctrl+3** и **Ctrl+4** открывают аккаунты, игру, монитор и историю. **Ctrl+F** включает поиск, **Ctrl+J** открывает страницу игры и друзей, **Ctrl+M** переключает мини-окно. В задачах **Ctrl+Z** отменяет последнее доступное изменение.

## Как снизить нагрузку

- Закройте лишние страницы сайта после входа и сверните Orbit. По умолчанию менеджер использует программный рендеринг WPF. Режим `--gpu-ui` возвращает стандартный рендеринг WPF для сравнения. Эта настройка действует только на интерфейс Orbit.
- В разделе **Окна Player → В игре** нажмите замок нужного окна. На новой установке управление выключено. В **Лимитах** можно отдельно разрешить управление подтверждёнными запусками Orbit. Остальные окна остаются в режиме наблюдения.
- Начните с мягкого режима. Доступные Windows эко-ядра и снижение частоты фоновых таймеров можно настроить отдельно. При возврате фокуса Orbit пытается восстановить изменённые им параметры. Жёсткий лимит CPU может снизить плавность.
- Для проверки нажмите **Сравнить фон** в уже загруженной игре. Положение окна временно изменится. Сравнивайте одинаковые сцены с одинаковыми настройками графики.
- Опция **При нехватке** разрешает однократное освобождение части резидентной памяти свёрнутого Player при устойчивом дефиците ОЗУ. При возврате в игру возможна задержка. Объём занятой физической памяти может восстановиться. Снижение резидентной памяти и снижение объёма выделенной памяти — разные показатели.

[Подробнее о настройках и измерениях](docs/performance.md)

## Приватность

Локальные данные находятся в `%LOCALAPPDATA%\OrbitRoblox`. Каталог с подписями и настройками защищён Windows DPAPI для текущего пользователя. WebView2 хранит данные сайта отдельно. Локальные отчёты о замерах включают числовые показатели и название игры. **Содержимое папки следует хранить в тайне.** При повреждении каталога приложение предлагает восстановить проверенную резервную копию, когда она доступна. Старый файл сохраняется отдельно.

Для новых установок по умолчанию показываются инициалы. При включении скинов видимые ники используются в запросах к публичным сервисам Roblox. Статистика времени опирается на локальные признаки подключения к игре и может быть неполной. Подпись профиля и миниатюра не подтверждают личность вошедшего пользователя.

Если Roblox возвращает 429, остановите попытки и дождитесь снятия ограничения. Проходите проверки на официальной странице. Используйте только собственные аккаунты. Проект не поддерживает обход проверок, инъекцию кода, игру за пользователя и мультизапуск. Учитывайте [правила Roblox для сторонних программ](https://en.help.roblox.com/hc/en-us/articles/56300668614548-Third-Party-Programs-and-Your-Roblox-Account). Orbit — независимый проект, не связанный с Roblox Corporation.

## English guide

Orbit is an independent, local Windows x64 desktop manager for your own Roblox profiles. **The interface is in Russian.** It includes a game library, an optional public avatar view, manual task tracking, session measurements and an opt-in background performance mode.

1. Download the [Windows ZIP](https://github.com/Per5903/Orbit/releases/download/v1.12.0/Orbit-1.12.0-Windows-x64.zip), verify its hash and extract all files to the same folder. Close any previous version before upgrading. Windows 10 or 11 x64, .NET Framework 4.8+, Edge WebView2 Runtime and the official desktop Roblox Player are the supported setup.
2. Run `Orbit.exe`. To preview the UI with fictional accounts, use `.\Orbit.exe --demo` from PowerShell. `Orbit-Quick.exe` tries to start Player with its current app session when no client is running.
3. Use **Добавить аккаунт** to add your username, **Войти** to sign in on Roblox, and **Играть** to play. Verify the signed-in name on the site. Close Player before switching to another profile. Individual launches need a clean start. See the [group preview](docs/party.md#english) for the separate 2–5 profile queue.
4. Use **Окна Player** to grant control to a specific window and **Нагрузка** to review performance. Background changes are optional. No fixed FPS or memory savings are guaranteed.

Keep your local data folder, login information, launch links and browser files private. The app does not collect passwords in profile cards. Sign-in is handled by Roblox in WebView2. Enable skins only if you want Roblox to receive the usernames shown on screen. Orbit does not automate gameplay or security challenges.

### Verify a download

Download `SHA256SUMS.txt` from the same [release](https://github.com/Per5903/Orbit/releases/tag/v1.12.0) and compare the first file's hash with the matching line in the manifest.

```powershell
Get-FileHash -Algorithm SHA256 -LiteralPath .\Orbit-1.12.0-Windows-x64.zip
Get-Content -LiteralPath .\SHA256SUMS.txt
```

The Windows executables are unsigned. The SHA-256 hashes help verify file integrity. Use the repository's Releases page as the distribution source.

### Build from source

Use a Windows x64 desktop session with .NET Framework 4.8+ and PowerShell 5.1 or 7. Clone this repository, review the script and run the following in the repository root.

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\build.ps1 -Test
```

The build uses the .NET Framework C# compiler, restores Microsoft.Web.WebView2 1.0.2903.40 from NuGet and verifies the package SHA-256 before extraction. No Visual Studio installation is required. `-SdkPackage` accepts a local copy of that exact package for offline builds. Output is written to `artifacts\Orbit`.

Use `-FullTest` to include the local WebView2 fixture and timing suite. Tests run separately from the live catalog and never start Roblox. WebView2 Runtime is needed for the full suite. Generated screenshots, test logs and reports are local artifacts.

[Contributing](CONTRIBUTING.md) · [Release history](CHANGELOG.md) · [Third-party notices](THIRD_PARTY.md)
