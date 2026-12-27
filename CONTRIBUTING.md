# Contributing to Orbit

Start with [the setup guide](README.md). Use Windows x64, Windows PowerShell 5.1 or PowerShell 7 and .NET Framework 4.8. The build downloads and verifies a pinned WebView2 SDK. You can also supply the same package using `-SdkPackage`.

For a change, explain the user-visible problem and how you tested it. Use the local test suite and add a focused regression check. UI changes should include a screenshot using fictional data and should fit both a 980 × 610 window and a larger display. Check high scaling, keyboard navigation and a new installation.

Keep changes local by default. Start real software only with explicit permission in a dedicated test environment. Use the offline WebView2 fixture for sign-in and launch tests. Don't submit real account names, cookies, launch links, private logs, catalogs or device-specific file paths.

For performance comparisons, record the same workload before and after the change. Include duration, focus state and whether Player was already in a game. Separate total CPU, Player CPU, Orbit CPU, private resident RAM and committed memory.

## Сообщения об ошибках

Укажите версию Orbit, сборку Windows, масштаб экрана, действия для воспроизведения и ожидаемый результат. Для скриншотов используйте `Orbit.exe --demo`. Не прикрепляйте папку OrbitRoblox, адреса запуска, полные журналы или данные входа. Проблемы с приватностью сообщайте через закрытый канал GitHub, если он доступен.
