# Orbit 1.13.0-preview.1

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

## Вход и пати в GPO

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

The GPO destination is a shared reminder. Server entry, invitations and acceptance happen manually in the game. Confirm who arrived and joined on the cards. The assistant sorts the outstanding invitations. The server code stays in memory until cleared or Orbit exits. Other programs can read copied values. WebView2 may retain invitation URLs in browser history.

Optional background savings protect the leader and foreground window. Minimize GPO windows yourself. After a world transfer, confirm the new arrivals and use **Экономия в игре** if needed. The isolated suite checks synthetic five-window counters and queue decisions. It does not measure live GPO CPU, RAM or FPS.
