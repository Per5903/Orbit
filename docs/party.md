# Orbit 1.13.0-preview.8

Локальная предварительная сборка для Windows x64. Стабильная [1.12.0](https://github.com/Per5903/Orbit/releases/tag/v1.12.0) открывает один Player.

> [Правила Roblox](https://en.help.roblox.com/hc/en-us/articles/56300668614548-Third-Party-Programs-and-Your-Roblox-Account) запрещают сторонний мультизапуск на одном устройстве и программы, играющие вместо пользователя. Возможны ограничения аккаунтов. Эта сборка не проверена на пяти реальных игровых клиентах.

## Как устроена группа

**Версии Player** оставляет «Авто» по умолчанию. Если Roblox переключает установленную сборку при запуске конкретной карточки, нажмите кнопку возле неё и выберите сборку, которую загрузил Roblox. Orbit сверяет первые две части версии EXE с зарегистрированным Player и проверяет подписи EXE и соседней DLL. Если найдено несколько подходящих установок с одинаковым номером, выбрать этот номер нельзя. Выбор действует на один запуск. Если сборка исчезла, запуск остановится. Обновления Roblox не отключаются.

**Ферма → Мультизапуск** собирает от двух до шести выбранных карточек. Сверьте вход на сайте Roblox для каждой карточки. Подпись задаётся вручную и может отличаться от настоящего имени. Первая карточка — лидер.

| Вариант | Что произойдёт |
| --- | --- |
| Обычная игра | Для всех выбрана одна игра. Roblox может распределить игроков по разным серверам. |
| К лидеру | Лидер запускает игру. Для остальных открывается его профиль. Нужны разрешение на присоединение и кнопка Join на сайте Roblox. |
| Приватка | Для всей группы используется одно приглашение Roblox. Проверьте, что владелец дал доступ каждому, и сверьте название игры на сайте. |
| GPO | Открывается меню Grand Piece Online. Для сервера внутри игры есть отдельное поле кода. |

Открытые окна и фоновые процессы Player блокируют начало новой группы. Состав проверяется и перед каждым шагом. Следующий профиль ждёт предыдущего подключения и стабильных показателей CPU и памяти. При неясном результате запуска Orbit не повторяет запрос. При 429 или проверке приостановите запуск и следуйте подсказкам Roblox. «Остановить» сохраняет уже открытые игры.

**Составы** сохраняют название, игру и порядок карточек. Добавление шестой карточки выполняется вручную. Создайте копию состава, чтобы поменять игру или лидера для нового сценария. Если карточка удалена, замените её в редакторе. Подставлять другой профиль по похожему имени Orbit не будет. Секреты и настройки приглашений в состав не входят.

## Проверка на одном клиенте

В карточке с проверенным входом нажмите стрелку рядом с **Играть → Grand Piece Online → В Player**. Если на [странице GPO](https://www.roblox.com/games/1730877806/Grand-Piece-Online) появляется **Content not accessible**, остановитесь здесь. Roblox не указывает причину в этом сообщении. Если разработчики объявили об обновлении, дождитесь открытия игры и проверьте запуск на одной карточке. Менять аккаунт не требуется. Код VIP понадобится только внутри GPO.

Дождитесь главного меню и оставьте окно развёрнутым. В Orbit откройте **Ферма → Мультизапуск → GPO → Проверить меню GPO**. Кнопка доступна после подтверждения подключения одного клиента, запущенного из этого экземпляра Orbit.

Проверка ищет именованные элементы Windows в окне Player. Она не переключает фокус, не вводит код, не запускает других игроков и не приглашает в пати. Если меню не обнаружено, проверьте, что загрузка закончилась. Если Windows по-прежнему не видит кнопок, используйте ручной режим. Даже успешная проверка не гарантирует, что игра предоставит доступ к следующим экранам.

## Экспериментальный автовход

**Orbit пока не распознаёт меню GPO через [Windows UI Automation](https://learn.microsoft.com/en-us/dotnet/api/system.windows.automation.invokepattern).** Для входа на сервер и сбора пати используйте [ручной режим](#ручной-вход-и-пати-в-gpo). В [документации Roblox](https://create.roblox.com/docs/reference/engine/classes/ScreenGui) нет гарантии доступности элементов меню для Windows. В таблице ниже приведены требования экспериментального режима.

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

**Проверки.** Автономные тесты на пяти участниках моделируют положительные и отрицательные ответы. Отдельный тест проверяет 102 шага на пяти окнах WPF через Windows. Для всех 34 действий он сверяет выбранные поля и кнопки с ожидаемыми целями. Для сохранения фокуса тесты записывают выбранную цель в памяти, не отправляя нажатия и код в Player. Эти тесты не проверяют выполнение действий в живой игре.

## Приглашения по никам

![Настройка локального и внешнего получателей](party-setup.png)

1. Поставьте выбранного лидера первым. Откройте **GPO**, выберите First Sea или Second Sea и нажмите **Авто · выкл**. Сверьте реальные ники в игре.
2. В **Кого приглашать в пати** вводите по одному точному @нику. **Из группы** добавляет участников кроме лидера. Галочкой можно выключить каждого отдельно. Для применения нажмите **Вход + пати**.
3. Пустой список означает разовый сбор всей группы. С непустым списком приглашения получают только отмеченные игроки. Если выключены все, новых отправок нет. Внешний игрок принимает сам. Автоприём возможен только в проверенном окне группы и только от выбранного лидера.
4. На время проверки оставьте развёрнутыми окна лидера и включённых участников. Для приглашения нужен доступный Windows состав пати с ролью лидера и точная кнопка. Локально дополнительно проверяются оба окна, сервер и состояние вне пати.
5. Если игрок уже в пати, отправки нет. После приглашения переключатели не сбрасывают ожидание. Для нового приглашения требуется подтверждённое вступление и новый выход. Неясная доставка не ведёт к повторным отправкам. **Остановить контроль** оставляет Player открытым.

Если Windows не видит отдельных элементов меню, перейдите к ручной сверке.

## Ручной вход и пати в GPO

**Что проверено.** Два игрока вручную вошли на один приватный сервер через **Обычный** и собрали пати в GPO. Приглашение и его принятие выполняются в самой игре.

1. Выберите лидера и общее направление. Оставьте все окна в главном меню до окончания очереди. [Выбор моря](https://gpovalues.com/updates/patch/balance-update-2026-10-16) может сохраняться. Сверьте море во всех окнах.
2. В каждом окне откройте **Частные серверы / Присоединение друзей**. Введите код в нижнее поле **Код Сервера** и нажмите вне поля, чтобы отправить код. При **INVALID CODE!** проверьте его у владельца сервера.
3. Для входа в игровой мир выберите **Обычный**. Сверьте море и сервер с лидером в самой игре. Когда лидер и участник окажутся на одном сервере, отметьте **Я на сервере** на обеих карточках в Orbit.
4. Откройте **Сбор пати**. Для первого приглашения отметки **Я в пати** не нужны. Сверьте настоящий ник участника в игре. Если он совпадает с карточкой, **Сверил → Копировать** скопирует имя без знака @.
5. В окне лидера внизу экрана GPO откройте **Группа**. Введите ник в поле **Имя пользователя**. Убедитесь, что игра нашла нужного игрока, и нажмите **Пригласить**.
6. В окне участника нажмите **Принять** справа внизу. У лидера появится сообщение **has joined your party**. Проверьте оба окна. Каждый игрок должен видеть слева полосы второго участника.
7. Закройте список Orbit. Отметьте **Я в пати** сначала у лидера, затем у вступившего участника. В ручном режиме **Следить за составом** учитывает только ваши отметки. Смена направления или кода их сбрасывает. Для Trade Hub предусмотрены только отметки входа.

Отдельная [Roblox Party](https://en.help.roblox.com/hc/en-us/articles/32461054421012-Party-FAQ) позволяет выбрать четырёх друзей в Chat → Start Party и использовать Play → Join with Party. Это приглашение в игру. Приватный сервер и пати GPO выбираются внутри игры.

Ссылка Roblox не попадает в каталог. Неиспользованное приглашение удаляется через 15 минут. WebView2 может сохранять историю сайта. Orbit держит введённый код GPO в памяти до сброса или выхода. При ручном копировании буфер доступен другим приложениям. Через 30 секунд Orbit пытается очистить собственную копию, если содержимое всё ещё принадлежит ему.

## Производительность

«Экономия фона» действует в пределах сеанса. Лидер и текущее активное окно защищены от групповых ограничений. В обычном режиме фоновое окно может свернуться один раз при переходе к другому участнику. GPO нужно сворачивать вручную. После переноса в другой мир первоначальное подтверждение может пропасть. Отметьте вход и при необходимости выберите «Экономия в игре» для повторного подтверждения окон. Если была изменена привязка процесса или окно заблокировано вручную, групповое разрешение не выдаётся.

В preview.8 Orbit реже перерисовывает интерфейс. После отмены запуска свёрнутая страница WebView2 может снова переходить в спящий режим. Мониторинг, отчёт об ОЗУ и замер в игре используют один набор счётчиков за интервал. В автономном тесте на пять окон приходится пять чтений счётчиков за интервал. Изменения касаются нагрузки менеджера. Выигрыш в CPU, ОЗУ и FPS в самой GPO не измерен.

**АФК / Напоминания** доступны после подтверждения запуска группы. Включайте по одному окну или сразу все. Через 15 минут появляется напоминание. «Проверил» запускает новый отсчёт. «Стоп» выключает все напоминания. Потеря привязки отключает напоминание для этого окна. Orbit не имитирует ввод и не предотвращает отключение за бездействие.

При потере окна группа показывает его после двух полных проверок. Повтор обычной игры возможен по отдельной команде только при отсутствии всех Player. Для других маршрутов повтор отключён. [Что показывают замеры и прогноз](performance.md).

## English

**Версии Player** defaults to Auto. If Roblox switches builds for a specific profile, click its button to choose the build opened by Roblox. Orbit matches the major and minor version of the EXE to the registered Player and verifies the signatures of both the EXE and its adjacent DLL. Duplicate build numbers are excluded. The choice lasts one launch. If the build is no longer available, the launch stops. Roblox updates remain enabled.

This local preview adds a separate queue for two through six selected profiles. [Roblox rules](https://en.help.roblox.com/hc/en-us/articles/56300668614548-Third-Party-Programs-and-Your-Roblox-Account) prohibit third-party multi-instance tools and automatic gameplay. Account restrictions are possible. Stable 1.12.0 remains separate.

Use **Ферма → Мультизапуск**. Check signed-in identities before starting. The queue requires zero running Player processes. It waits for the previous connection and resource headroom. It stops on an uncertain launch. Stopping the queue leaves existing windows open. A leader profile or a private server invitation may require Join on Roblox.

Select Grand Piece Online from the arrow beside **Играть** on a single profile card. If Roblox reports **Content not accessible**, the game itself has not opened. The page alone does not establish a problem with the account. If the developers have announced maintenance, wait for reopening and try a single profile first. A VIP code is only needed inside GPO.

Once the main menu is visible, use **Ферма → Мультизапуск → GPO → Проверить меню GPO**. This read-only check requires a verified connection from this instance of Orbit. It needs no server code and checks the menu only. Success does not establish support for joining a server or inviting players.

GPO is manual by default. Orbit still cannot detect the GPO menu through Windows UI Automation. Use [manual entry and party setup](#manual-gpo-entry-and-party-setup). The opt-in **Вход + пати** experiment requires accessible Windows controls. In **Ники в игре**, correct the per-run player names if needed. Keep the windows visible. The queue checks the previous menu before loading another Player. Missing controls or a mismatch stop the sequence. Continuing after the unsupported-menu warning switches to manual entry.

The experiment needs a named account, a writable Server Code field, a separate join button, world selection, server IDs, explicit party roles and an invitation labelled with the leader’s username. It does not send global input. A provider might activate a window. An action already sent cannot be recalled. Isolated checks use mock responses for five players and inspect an offscreen WPF fixture with simulated writes. They do not prove compatibility with the actual game.

Use **Составы** to save an ordered selection with a game. **Из группы** adds followers to the invitation list. You can also add exact external usernames. A nonempty list limits invitations to enabled entries. An empty list uses the one-time local group flow. Local acceptance requires the selected leader. External players respond for themselves. Turning a recipient off and on preserves a pending invitation. Only a confirmed return followed by a new absence allows another invitation. **Остановить контроль** ends observation without closing Player.

### Manual GPO entry and party setup

Two players manually joined the same private server through **Обычный** and formed a GPO party. Send and accept the invitation inside the game.

1. Keep all clients in the main menu until the queue finishes. Check the selected sea in each window.
2. Open **Частные серверы / Присоединение друзей** in each window. Enter the code in the lower **Код Сервера** field and click outside it to submit. If **INVALID CODE!** appears, verify the code with the server owner.
3. Choose **Обычный** to enter the game world. Check the sea and server against the leader's. Mark **Я на сервере** for the leader and recipient in Orbit.
4. Open **Сбор пати**. The first invitation requires no party membership marks. Check the exact username in the game. If it matches the card, choose **Сверил → Копировать** to copy it without the @ sign.
5. In the leader's GPO window, open **Группа** at the bottom of the screen. Enter the username in **Имя пользователя**. Check that the game found the right player and choose **Пригласить**.
6. In the recipient's window, choose **Принять** at the bottom right. The leader should see a message ending in **has joined your party**. Check both windows. Each player should see the other player's status bars on the left.
7. Close the Orbit list. Mark **Я в пати** for the leader first, then for the member. Manual tracking uses only your marks. Changing the code or destination clears them. Trade Hub tracks arrivals only. Roblox Party is separate from the GPO party.

The server code stays in memory until cleared or Orbit exits. Other programs can read copied values. After 30 seconds, Orbit tries to clear its own clipboard entry if it has not changed. WebView2 may retain invitation URLs in browser history.

### Performance and reminders

Preview.8 reduces unnecessary Orbit redraws and allows a minimized WebView2 page to sleep after a cancelled launch.

Optional background savings protect the leader and foreground window. Minimize GPO windows yourself. After a world transfer, confirm the new arrivals and use **Экономия в игре** if needed. The isolated suite checks synthetic five-window counters and queue decisions. It does not measure live GPO CPU, RAM or FPS.

AFK reminders are opt-in per verified group window. The 15-minute timer only prompts you to check the game. It does not generate input or prevent disconnection. Recovery requires two reliable observations, no running Player and an explicit single-profile action for an ordinary game. Private and GPO routes cannot be replayed automatically.


Сравнение нагрузки группы (3–6 окон)
------------------------------------

В разделе «Окна Player» выберите «Сравнить группу». Для GPO сначала проверьте мир в игре и отметьте «Я на сервере» у каждого участника. За 12 секунд вернитесь к лидеру и оставьте его в фокусе на 30 секунд. Измените один параметр фона и в течение пяти минут нажмите «Начать B». Повторите замер в той же сцене. Сравнение не меняет окна и настройки. Частная ОЗУ отражает резидентные страницы, commit — объём выделенной памяти. Сумма рабочих наборов может учитывать общие страницы несколько раз.

Group comparison (3–6 players)
------------------------------

Choose «Окна Player» → «Сравнить группу». In GPO, first verify the world and mark each arrival manually. Return to the leader within 12 seconds and keep it focused for 30 seconds. Change one background setting, choose «Начать B» within five minutes and repeat in the same scene. This comparison never controls windows. Private working set measures resident memory. Commit measures allocated memory. Summed working sets may double-count shared pages.


Интервал 90 с / Group spacing
------------------------------

Опция «Интервал 90 с» в мультизапуске оставляет минимум 90 секунд от запуска Player до открытия страницы следующей карточки. Она выключена по умолчанию и действует до закрытия Orbit. Запуск всё равно ждёт подтверждения подключения и запаса ресурсов. При ошибке 429 дождитесь снятия ограничения. Orbit не повторяет запрос автоматически.

Enable «Интервал 90 с» to leave at least 90 seconds between starting a Player and opening the next group page. This setting defaults to off and lasts until Orbit exits. Connection and resource checks still apply. Wait for the service to lift a 429 rate limit. Orbit will not retry automatically.
