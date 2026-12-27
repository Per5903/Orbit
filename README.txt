ORBIT 1.13.0-preview.8     Windows x64       Интерфейс на русском языке

Быстрый старт
1. Распакуйте весь архив в отдельную папку, например в «Документы».
   Сохраните оба приложения и три библиотеки DLL рядом. Установка от имени
   администратора не нужна. Файлы Orbit не имеют цифровой подписи издателя.
2. Запустите Orbit.exe. Для знакомства без входа откройте терминал в папке
   с программой и выполните .\Orbit.exe --demo
3. Нажмите «Добавить аккаунт» и укажите ник. Нажмите «Войти» в карточке.
   Введите данные только на сайте Roblox. Проверьте имя и закройте окно сайта.
   Подпись в Orbit может отличаться от имени в сеансе.
4. Выберите игру в библиотеке или стрелкой рядом с «Играть». Пройдите
   проверку Roblox вручную, если её запросят. Для смены аккаунта закройте
   текущий Player и проверьте трей. Обычный запуск из карточки требует свободного Player.
5. Если нужны картинки, откройте «Аккаунты» → «Скины». Для получения
   публичных миниатюр имена видимых карточек отправляются в Roblox.

Что понадобится
• Windows 10 или 11 x64 и .NET Framework 4.8 либо новее.
• Для входа нужен Microsoft Edge WebView2 Runtime, для игры — официальный
  настольный Roblox Player. Устанавливайте их с сайтов Microsoft и Roblox.
• Перед открытием Player Orbit проверяет подписи Roblox Corporation у
  RobloxPlayerBeta.exe и RobloxPlayerBeta.dll. Если обычная установка
  не прошла проверку, нужна ровно одна другая проверенная копия.
  Системный обработчик ссылок остаётся без изменений. Если игра недоступна
  на сайте, проверьте объявления разработчиков. Во время обновления
  дождитесь открытия игры. Код VIP понадобится только внутри GPO.
• Orbit-Quick.exe запрашивает запуск Player с его текущим входом до открытия
  менеджера, если нет открытого клиента и хватает ресурсов. Карточку
  профиля эта команда не выбирает. Для обычной работы используйте Orbit.exe.
• Перед обновлением полностью закройте прежний Orbit. Не удаляйте его данные.
  Не запускайте одновременно разные версии или копии Orbit.

Игра и ресурсы
• В preview.8 Orbit реже перерисовывает интерфейс. После отмены запуска
  свёрнутая страница WebView2 может снова переходить в спящий режим.
• «Окна Player» → «В игре». Нажмите замок нужного окна, чтобы разрешить
  управление до конца сеанса. В «Лимитах» можно отдельно разрешить управление
  подтверждёнными запусками из карточки. Остальные окна защищены.
• Сначала попробуйте мягкий режим. Фоновая экономия действует на свёрнутое
  окно с разрешением. Активная игра сохраняет приоритет. Доступность эко-ядер
  зависит от Windows и процессора. Жёсткое ограничение CPU может вызвать рывки.
• «Сравнить фон» запускает сравнение на разрешённом окне. Во время замера
  оно сворачивается и возвращается. Для честного сравнения оставайтесь в одном
  месте игры и не меняйте другие настройки.
• «Нагрузка» → «Монитор» → «При нехватке» включается отдельно. При дефиците
  ОЗУ возможна небольшая задержка при возврате в игру. Резидентная память
  может снова вырасти. «Тест игры» и «История» помогают сравнить показатели.
• Сверните Orbit и закройте ненужные страницы после входа. Для сравнения
  рендеринга интерфейса доступна команда .\Orbit.exe --gpu-ui
• «Игры» → «Вместе» открывает профили друзей и заявки на сайте Roblox.

Карточки и сайт
• Шрифты Inter и Inter Display встроены в оба приложения Orbit.
  Отдельная установка не требуется. Лицензия в Inter-LICENSE.txt.
• «Запуск» показывает игру для следующего запуска. Выберите другую игру
  стрелкой рядом с «Играть». В окне сайта нажмите процент для сброса масштаба.
• Выберите 2–6 карточек и нажмите «Мультизапуск» для настройки состава.

Группа до шести человек в версии 1.13.0-preview.8
• По правилам Roblox сторонний мультизапуск на одном устройстве запрещён.
  Возможны ограничения аккаунта. Эта сборка экспериментальная.
• «Ферма» → «Мультизапуск». Выберите от 2 до 6 своих профилей. Проверьте
  каждый вход отдельно, поскольку ник на карточке может отличаться.
  Перед стартом не должно быть открытых или фоновых Player.
  Очередь ждёт подтверждения каждого подключения, запаса CPU и ОЗУ.
  При остановке открытые игры останутся. При 429 дождитесь снятия ограничения.
• «Обычная игра» может распределить игроков по разным серверам. «К лидеру»
  открывает профиль первого игрока, если у остальных есть доступ к Join.
  В «Приватке» укажите одно приглашение Roblox для всей группы. Проверьте
  игру на сайте. Приложение не сохраняет ссылку в каталоге, но сайт может
  сохранять историю переходов. Для повторной группы введите ссылку заново.
• Для проверки одного клиента откройте Grand Piece Online из карточки.
  В главном меню оставьте Player развёрнутым. Выберите «Мультизапуск» →
  GPO → «Проверить меню GPO». Код не нужен. Orbit проверит, видны ли
  Windows меню, имя и кнопка Private Servers. Игра не получит нажатий.
• В GPO по умолчанию действует ручной режим. Для проверки автоматического
  входа задайте код, выберите First Sea или Second Sea и откройте
  «Авто · выкл» → «Вход + пати». Если имена на карточках отличаются,
  в «Ники в игре» укажите настоящие @ники только для этого запуска.
  Подтвердите состав группы и оставьте окна Player развёрнутыми.
• Orbit пока не распознаёт меню GPO через Windows UI Automation.
  Войдите на сервер и соберите пати вручную в самой игре.
  Если Windows не видит меню или имя лидера, очередь остановится перед
  вторым клиентом. «Продолжить» в этом случае включает ручной режим.
  Для автовхода нужны отдельные доступные элементы Windows для поля кода,
  кнопки входа, мира, ID сервера и приглашения с указанием отправителя.
  Если Windows не видит отдельных кнопок и полей,
  закончите вход вручную. Не повторяйте действие, пока не проверите игру.
  «Остановить автовход» прекращает новые действия. Окна не закроются.
• Ручной вход в GPO. Дождитесь окончания очереди. В каждом окне откройте
  «Частные серверы / Присоединение друзей». Заполните нижнее поле
  «Код Сервера» и нажмите вне поля. При INVALID CODE! проверьте код.
  Для входа в мир выберите «Обычный». Сверьте море и сервер с лидером.
  Так два игрока вручную вошли на один приватный сервер и собрали пати.
  Код хранится в памяти до сброса или выхода. При ручном копировании
  другие программы могут читать буфер. Через 30 секунд Orbit пытается
  очистить только свою копию. Смена направления сбрасывает отметки.
• В «Авто · выкл» → «Кого приглашать в пати» добавляйте @ники по одному
  или кнопкой «Из группы». Первым поставьте лидера. Выберите «Вход + пати».
  Непустой список ограничивает отправку отмеченными именами. Выключатели
  не сбрасывают ожидающее приглашение. После подтверждённого вступления
  и нового выхода возможен один новый инвайт. Внешний игрок отвечает сам.
  Пустой список запускает разовый сбор группы. Окна включённых участников
  и лидера должны оставаться развёрнутыми. «Остановить контроль» завершает
  проверку и оставляет игру открытой. Проверено только на макетах меню.
• «Составы» сохраняют игру и порядок карточек. Удалённого участника нужно
  заменить в редакторе. Код и ссылки в составе не сохраняются.
• «АФК / Напоминания» доступны после запуска группы. Отметьте нужные окна.
  Через 15 минут Orbit напомнит проверить игру. «Стоп» выключит все таймеры.
  Ввод не имитируется. Игра может отключить за бездействие.
• При потере окна повтор запуска выполняется только по отдельной команде
  и при отсутствии всех Player. Доступно только для обычной игры.
• Прогноз на 6 и 10 окон требует замеров хотя бы двух подключённых игроков
  в одном плейсе. Десять окон в этой версии не запускаются.
• Для первого приглашения отметьте «Я на сервере» у лидера и участника.
  Откройте «Сбор пати» и сверьте ник с игрой. В окне лидера внизу экрана
  GPO откройте «Группа» и введите ник в поле «Имя пользователя».
  Сверьте найденного игрока и нажмите «Пригласить». В окне участника
  нажмите «Принять» справа внизу. У лидера появится «has joined your party».
  Убедитесь, что каждый игрок видит слева полосы второго участника.
  Закройте список Orbit и отметьте «Я в пати» сначала у лидера, затем
  у участника.
  «Следить за составом» в ручном списке учитывает только ваши отметки.
  Группа Roblox Party и внутриигровая пати GPO работают отдельно.
• «Экономия фона» действует только в сеансе. Фоновое окно группы может
  свернуться один раз при переходе к другому участнику. GPO автоматически
  не сворачивается. После перехода в мир отметьте вход и при необходимости
  включите «Экономия в игре». Сверните фоновые окна сами. Лидер и активная
  игра сохраняют приоритет. Проверок производительности в GPO пока не было.

Сочетания
Ctrl+1       Аккаунты                 Ctrl+F    Поиск
Ctrl+2       В игре                   Ctrl+J    Игра и друзья
Ctrl+3       Монитор                  Ctrl+M    Мини-окно
Ctrl+4       История                  Ctrl+Z    Отменить последнее действие в задачах

Данные и помощь
• Папка %LOCALAPPDATA%\OrbitRoblox содержит локальный каталог, резервную
  копию, данные входа WebView2 и отчёты. Каталог защищён Windows DPAPI для
  текущего пользователя Windows. Не публикуйте и не пересылайте эту папку.
  Сохранения каталога не переносят сеансы сайта на другие компьютеры.
• При ошибке основного каталога Orbit предложит восстановить проверенную
  резервную копию, если она доступна. Подтверждение остаётся за вами.
• При 429 или CAPTCHA остановите попытки и дождитесь решения на стороне
  Roblox. Не передавайте ник с паролем, cookie и ссылки запуска в чат
  или в отчёты об ошибке. Учитывайте правила Roblox.
• Orbit — независимый проект. Roblox и Microsoft не являются его издателями.
  Условия компонентов WebView2 прилагаются в WebView2-LICENSE.txt и
  WebView2-NOTICE.txt.

English quick start
Extract all files together. Run Orbit.exe on Windows x64. The user interface
is in Russian. For a local preview run .\Orbit.exe --demo from PowerShell.
Orbit verifies the installed Player EXE and DLL. It can select a single
verified alternative without changing the registered protocol handler.
When a game is unavailable, check the developer’s announcements. During
maintenance wait for reopening before trying again. A VIP code is only
used inside GPO.
Inter and Inter Display are bundled. See Inter-LICENSE.txt.
Preview.8 reduces unnecessary redraws and allows a minimized WebView2 page
to sleep after a cancelled launch.
Sign in only through Roblox. The experimental group queue needs a clean start
with no running Player. Roblox prohibits third-party multi-instance tools
and may restrict accounts. There is no live performance validation for GPO.
Use Ферма → Мультизапуск to prepare 2–6 profiles. The first is the leader.
To check a single client, start Grand Piece Online from its profile card.
Keep the main menu visible. In Мультизапуск → GPO choose Проверить меню GPO.
This read-only probe checks Windows controls without entering a code.
GPO is manual by default. Wait for the queue to finish. In each window open
Частные серверы / Присоединение друзей. Fill in the lower Код Сервера field
and click outside it. Check the code if INVALID CODE! appears. Select Обычный
to enter the world. Check the sea and server against the leader's. Two
players manually joined the same private server and formed a party this way.
Mark Я на сервере for the leader and recipient. In Сбор пати check the exact
username. In the leader's GPO window open Группа at the bottom of the screen.
Enter the username in Имя пользователя. Check that the game found the right
player and choose Пригласить. The recipient selects Принять at the bottom right.
The leader should see a message ending in “has joined your party”. Each
player should see the other player's status bars on the left. Close the Orbit
list and mark Я в пати for the leader first, then the member.
The opt-in Вход + пати experiment depends on accessible Windows controls.
Orbit still cannot detect the GPO menu through Windows UI Automation.
Missing controls pause the queue. Continue manually if needed.
The code stays in memory until cleared or Orbit exits.
Other apps can read a copied code.
A group link is not saved in the catalog. WebView2 can keep website history.
Select 2–6 cards to open group setup. Запуск is the next game on the card.
Use Составы for saved groups. Кого приглашать в пати accepts exact usernames
with separate switches. Empty means one round of local invitations. External
players accept themselves. No retry until confirmed membership and exit.
АФК only provides 15-minute reminders. The app does not prevent idle kicks.
Background savings are optional. Minimize unrelated windows yourself.
Protect your local profile folder. Do not send sign-in data with bug reports.

https://github.com/Per5903/Orbit
https://github.com/Per5903/Orbit/releases

Перед сменой версии закройте Orbit. Сохраните отдельную копию файла
%LOCALAPPDATA%\OrbitRoblox\catalog.dat в личной папке. Запись из β4 удаляет
именованные составы β5. Восстанавливайте копию при закрытом менеджере под
той же учётной записью Windows, сохранив текущий файл отдельно.

Close Orbit before switching versions. Copy the file above to a private
folder. A save in β4 drops β5 named rosters. Restore the copy with Orbit
closed under the same Windows account. Keep the newer file separately.


Сравнение нагрузки группы (3–6 окон)
------------------------------------

В разделе «Окна Player» выберите «Сравнить группу». Для GPO сначала проверьте мир в игре и отметьте «Я на сервере» у каждого участника. За 12 секунд вернитесь к лидеру и оставьте его в фокусе на 30 секунд. Измените один параметр фона и в течение пяти минут нажмите «Начать B». Повторите замер в той же сцене. Сравнение не меняет окна и настройки. Частная ОЗУ отражает резидентные страницы, commit — объём выделенной памяти. Сумма рабочих наборов может учитывать общие страницы несколько раз.

Group comparison (3–6 players)
------------------------------

Choose «Окна Player» → «Сравнить группу». In GPO, first verify the world and mark each arrival manually. Return to the leader within 12 seconds and keep it focused for 30 seconds. Change one background setting, choose «Начать B» within five minutes and repeat in the same scene. This comparison never controls windows. Private working set measures resident memory. Commit measures allocated memory. Summed working sets may double-count shared pages.

«Версии Player» позволяет на один запуск выбрать для карточки другую
подписанную сборку той же версии, если её уже установил Roblox.
По умолчанию используется «Авто». Обновления остаются включены.

Версии Player lets you select another installed and signed build of the
same release for one group run. Auto is the default. Updates stay enabled.


Интервал 90 с / Group spacing
------------------------------

Опция «Интервал 90 с» в мультизапуске оставляет минимум 90 секунд от запуска Player до открытия страницы следующей карточки. Она выключена по умолчанию и действует до закрытия Orbit. Запуск всё равно ждёт подтверждения подключения и запаса ресурсов. При ошибке 429 дождитесь снятия ограничения. Orbit не повторяет запрос автоматически.

Enable «Интервал 90 с» to leave at least 90 seconds between starting a Player and opening the next group page. This setting defaults to off and lasts until Orbit exits. Connection and resource checks still apply. Wait for the service to lift a 429 rate limit. Orbit will not retry automatically.
