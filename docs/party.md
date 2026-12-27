# Orbit 1.13.0-preview.4

Локальная предварительная сборка для Windows x64. Стабильная [1.12.0](https://github.com/Per5903/Orbit/releases/tag/v1.12.0) открывает один Player.

> [Правила Roblox](https://en.help.roblox.com/hc/en-us/articles/56300668614548-Third-Party-Programs-and-Your-Roblox-Account) запрещают сторонний мультизапуск на одном устройстве и программы, играющие вместо пользователя. Возможны ограничения аккаунтов. Эта сборка не проверена на пяти реальных игровых клиентах.

## Как устроена группа

**Ферма → Мультизапуск** собирает от двух до пяти выбранных карточек. Сверьте вход на сайте Roblox для каждой карточки. Подпись задаётся вручную и может отличаться от настоящего имени. Первая карточка — лидер.

| Вариант | Что произойдёт |
| --- | --- |
| Обычная игра | Для всех выбрана одна игра. Roblox может распределить игроков по разным серверам. |
| К лидеру | Лидер запускает игру. Для остальных открывается его профиль. Нужны разрешение на присоединение и кнопка Join на сайте Roblox. |
| Приватка | Для всей группы используется одно приглашение Roblox. Проверьте, что владелец дал доступ каждому, и сверьте название игры на сайте. |
| GPO | Открывается меню Grand Piece Online. Для сервера внутри игры есть отдельное поле кода. |

Открытые окна и фоновые процессы Player блокируют начало новой группы. Состав проверяется и перед каждым шагом. Следующий профиль ждёт предыдущего подключения и стабильных показателей CPU и памяти. При неясном результате запуска Orbit не повторяет запрос. При 429 или проверке приостановите запуск и следуйте подсказкам Roblox. «Остановить» сохраняет уже открытые игры.

## Проверка на одном клиенте

В карточке с проверенным входом нажмите стрелку рядом с **Играть → Grand Piece Online → В Player**. Если на [странице GPO](https://www.roblox.com/games/1730877806/Grand-Piece-Online) появляется **Content not accessible**, остановитесь здесь. Roblox не указывает причину в этом сообщении. Если разработчики объявили об обновлении, дождитесь открытия игры и проверьте запуск на одной карточке. Менять аккаунт не требуется. Код VIP понадобится только внутри GPO.

Дождитесь главного меню и оставьте окно развёрнутым. В Orbit откройте **Ферма → Мультизапуск → GPO → Проверить меню GPO**. Кнопка доступна после подтверждения подключения одного клиента, запущенного из этого экземпляра Orbit.

Проверка ищет именованные элементы Windows в окне Player. Она не переключает фокус, не вводит код, не запускает других игроков и не приглашает в пати. Если меню не обнаружено, проверьте, что загрузка закончилась. Если Windows по-прежнему не видит кнопок, используйте ручной режим. Даже успешная проверка не гарантирует, что игра предоставит доступ к следующим экранам.

## Экспериментальный автовход

**Работа в реальной GPO не подтверждена.** Вариант предназначен для интерфейса, который предоставляет именованные элементы через [Windows UI Automation](https://learn.microsoft.com/en-us/dotnet/api/system.windows.automation.invokepattern). В [документации внутриигрового интерфейса Roblox](https://create.roblox.com/docs/reference/engine/classes/ScreenGui) нет гарантии, что такая поддержка доступна. Подписи ниже — требования эксперимента. Они не получены из живой GPO.

1. Выберите группу, перейдите в **GPO**, задайте код и нужное море. В **Авто · выкл** можно выбрать **Автовход** для сервера или **Вход + пати** для First Sea и Second Sea. По умолчанию используются ручные действия.
2. Если название карточки отличается от настоящего @ника, раскройте **Ники в игре**. Изменения действуют на один запуск и не попадают в каталог. Перед началом проверьте список приглашённых. Держите окна развёрнутыми.
3. При последовательном старте профилей Orbit проверяет доступность меню предыдущего участника до загрузки следующего. При первой же несовместимости очередь остаётся на паузе. После сообщения о неподдерживаемом меню **Продолжить** запускает оставшиеся окна в ручном режиме.
4. После появления всех окон Orbit сверяет имена и поля. Сначала идёт лидер, затем каждый следующий профиль. Сервер должен однозначно совпадать по идентификатору, включая регистр. Для пати требуется подтверждённая роль лидера. Автоприём допускается только по отдельной подписи отправителя в приглашении и после адресного запроса лидера. Состав проверяется с обеих сторон.
5. Если на любом этапе не хватает данных, переходы прекращаются. После остановки проверьте состояние игры вручную. Отправленные команды не отменяются и не повторяются. **Завершить группу** очищает локальные данные сопровождения и оставляет игры открытыми.

### Что проверяется

| Этап | Необходимые признаки |
| --- | --- |
| Главное меню | Группа Main Menu или Grand Piece Online, отдельный текст с текущим @ником, кнопка Private Servers |
| Код | Поле Server Code с поддержкой ValuePattern, отдельная кнопка Join Server или Join Private Server с InvokePattern |
| Мир | Именованная кнопка направления либо уже открытый правильный мир. В Server Info требуются имя игрока, мир и идентификатор. При выборе отдельного сервера нужна кнопка Join с точным ID лидера. |
| Пати | Party, явная роль лидера в Party Members и адресная кнопка Invite. В отдельном приглашении должны быть подпись From с @ником лидера и кнопка Accept. |

Один графический холст, поле только с подтверждением Enter, отсутствие никнейма, неоднозначные кнопки, чужой сервер или чужое приглашение не подходят. Программа не посылает системные нажатия клавиш и не нажимает по координатам. Если игра или провайдер меняют фокус при обработке действия, Orbit не пытается вернуть его принудительно. Код нужен в открытом виде на время вызова ValuePattern. Сайт и игра могут обрабатывать его на своей стороне. Orbit не записывает код и идентификатор сервера в отчёт.

**Проверки.** Автономные тесты на пяти участниках моделируют положительные и отрицательные ответы. Отдельный тест проверяет 102 шага на пяти окнах WPF через Windows. Для всех 34 действий он сверяет выбранные поля и кнопки с ожидаемыми целями. Для сохранения фокуса тесты записывают выбранную цель в памяти, не отправляя нажатия и код в Player. Фактическое выполнение действий в игре и расположение её элементов не проверены.

## Возврат основы в пати

![Настройка возврата на примере вымышленных аккаунтов](party-setup.png)

1. В **Аккаунтах** выберите 2–5 своих карточек и нажмите **Мультизапуск**. Через **Сменить лидера** поставьте твинка первым. Проверьте, что основа тоже в этой группе.
2. Выберите **GPO**, First Sea или Second Sea. Откройте настройки **Авто · выкл** и проверьте ники. В разделе **Возвращать основу в пати** выберите одну основу, затем нажмите **Вход + пати**. В подтверждении проверьте направление приглашения. Этот выбор действует только для текущей группы.
3. Первоначальный сбор охватывает всю группу. После подтверждения всех участников Orbit проверяет выбранную пару каждые 12 секунд. Окна этой пары должны оставаться развёрнутыми. Остальные можно свернуть.
4. Для возврата нужны один сервер и мир, отрицательная сверка членства с обеих сторон, явная надпись **Not in a party** и кнопка **Create Party** у основы. Кнопку создания Orbit при проверке не нажимает. Открытое приглашение блокирует повтор. Лидер приглашает по точному нику, основа принимает только от него. Новая попытка возможна лишь после подтверждённого возврата и следующего выхода.
5. Если состав неоднозначен, нужные поля скрыты или ответ не пришёл, контроль остановится. Проверьте состояние в игре. **Остановить контроль** прерывает наблюдение без закрытия Player. Для ручного списка выберите **Сбор пати → Следить за составом**. Укажите одного участника или всех, отмечайте отправку и вступление вручную. При выходе снимите отметку **В пати**.

Проверки на искусственном меню включают выход, возврат, устаревшие надписи и ожидающее приглашение. Они не подтверждают поддержку этих надписей в GPO.

## Ручной вход и пати в GPO

1. Выберите одного лидера и общее направление. [Описание игрового пропуска](https://www.rolimons.com/gamepass/12769541) перечисляет First Sea, Second Sea, Trade Hub и Universe Hub. [Выбор моря](https://gpovalues.com/updates/patch/balance-update-2026-10-16) может сохраняться. Проверьте море в главном меню у всех. Точный порядок экранов в текущей игре не проверялся.
2. Дождитесь окончания очереди. В каждом окне откройте [Private Servers](https://progameguides.com/roblox/roblox-gpo-private-server-codes-amp-commands/), вставьте приглашение в Server Code и нажмите Enter. Если игра предлагает выбрать сервер, укажите такой же, как у лидера. В Orbit выбор служит общей подсказкой.
3. После загрузки вручную отметьте, кто вошёл в нужный мир. Отметьте создание пати у лидера. «Сбор пати» покажет, кого ещё нужно пригласить. Сверьте ник каждого участника, скопируйте его при необходимости и отправьте приглашение в игре. После принятия отметьте вступление. Смена направления или кода сбрасывает отметки. Для Trade Hub предусмотрены только отметки входа.
4. Отдельная [Roblox Party](https://en.help.roblox.com/hc/en-us/articles/32461054421012-Party-FAQ) позволяет выбрать четырёх друзей в Chat → Start Party и использовать Play → Join with Party. Это приглашение в игру. Внутреннюю приватку GPO нужно выбирать в самой игре.

Ссылка Roblox не попадает в каталог. Неиспользованное приглашение удаляется через 15 минут. WebView2 может сохранять историю сайта. Orbit держит введённый код GPO в памяти до сброса или выхода. При ручном копировании буфер доступен другим приложениям. Через 30 секунд Orbit пытается очистить собственную копию, если содержимое всё ещё принадлежит ему.

## Производительность

«Экономия фона» действует в пределах сеанса. Лидер и текущее активное окно защищены от групповых ограничений. В обычном режиме фоновое окно может свернуться один раз при переходе к другому участнику. GPO нужно сворачивать вручную. После переноса в другой мир первоначальное подтверждение может пропасть. Отметьте вход и при необходимости выберите «Экономия в игре» для повторного подтверждения окон. Если была изменена привязка процесса или окно заблокировано вручную, групповое разрешение не выдаётся.

Мониторинг, отчёт об ОЗУ и замер в игре используют один набор счётчиков за интервал. В автономном тесте на пять окон приходится пять чтений счётчиков за интервал. Экономия относится к опросу менеджера. Проверки с реальной нагрузкой в GPO и измерения FPS не проводились.

## English

This local preview adds a separate queue for two through five selected profiles. [Roblox rules](https://en.help.roblox.com/hc/en-us/articles/56300668614548-Third-Party-Programs-and-Your-Roblox-Account) prohibit third-party multi-instance tools and automatic gameplay. Account restrictions are possible. Stable 1.12.0 remains separate.

Use **Ферма → Мультизапуск**. Check signed-in identities before starting. The queue requires zero running Player processes. It waits for the previous connection and resource headroom. It stops on an uncertain launch. Stopping the queue leaves existing windows open. A leader profile or a private server invitation may require Join on Roblox.

Select Grand Piece Online from the arrow beside **Играть** on a single profile card. If Roblox reports **Content not accessible**, the game itself has not opened. The page alone does not establish a problem with the account. If the developers have announced maintenance, wait for reopening and try a single profile first. A VIP code is only needed inside GPO.

Once the main menu is visible, use **Ферма → Мультизапуск → GPO → Проверить меню GPO**. This read-only check requires a verified connection from this instance of Orbit. It needs no server code and checks the menu only. Success does not establish support for joining a server or inviting players.

GPO is manual by default. The opt-in **Вход + пати** preview attempts to use standard Windows UI Automation controls. Its selectors are experimental assumptions, not recorded GPO controls. No live support has been verified. In **Ники в игре**, correct the per-run player names if needed. Keep the windows visible. The queue checks the previous menu before loading another Player. Missing controls or a mismatch stop the sequence. Continuing after the unsupported-menu warning switches to manual entry.

The experiment needs a named account, a writable Server Code field, a separate join button, world selection, server IDs, explicit party roles and an invitation labelled with the leader’s username. It does not send global input. A provider might activate a window. An action already sent cannot be recalled. Isolated checks use mock responses for five players and inspect an offscreen WPF fixture with simulated writes. They do not prove compatibility with the actual game.

For optional party restoration place your alternate account first with **Сменить лидера**. Choose First Sea or Second Sea, open **Авто · выкл**, select one main account under **Возвращать основу в пати**, then choose **Вход + пати**. Verify the pair before starting. After initial formation, the observer checks both windows every 12 seconds. Keep both visible. It requires the same room and named player controls, a positive **Not in a party** message and no pending invitation. One addressed invitation and acceptance are allowed per confirmed departure. Only verified membership on both sides re-arms the observer. Uncertain delivery or missing controls stop it. **Остановить контроль** stops observation. The separate **Сбор пати → Следить за составом** list tracks manual marks only.

In manual mode the GPO destination is a shared reminder. Server entry, invitations and acceptance happen in the game. Confirm who arrived and joined on the cards. The assistant sorts the outstanding invitations. The server code stays in memory until cleared or Orbit exits. Other programs can read copied values. WebView2 may retain invitation URLs in browser history.

Optional background savings protect the leader and foreground window. Minimize GPO windows yourself. After a world transfer, confirm the new arrivals and use **Экономия в игре** if needed. The isolated suite checks synthetic five-window counters and queue decisions. It does not measure live GPO CPU, RAM or FPS.
