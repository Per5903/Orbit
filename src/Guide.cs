using System;
using System.Windows;
using System.Windows.Controls;

partial class Orbit {
    void Help(){
        var guide=new Form(this,"Как пользоваться Orbit","Входы, проверку безопасности и подтверждение заявок выполняйте только на сайте Roblox.");
        guide.Width=570;
        Action<string,string,string,string> jump=(heading,shortcut,hint,target)=>{
            var button=Btn("",delegate{guide.Close();Navigate(target);},PanelBg);
            button.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            button.Padding=new Thickness(13,10,13,11);
            var head=Split(Row(Icon(GlyphFor(MainSection(target)),15,Accent),T(heading,15,White,true)),T(shortcut,12,"#D8CEFF",true));
            button.Content=Col(head,Wrapped(hint,13,Muted));Gap(guide.Body,button,9);
            System.Windows.Automation.AutomationProperties.SetName(button,heading);
        };
        jump("Аккаунты","Ctrl + 1    ·    Ctrl + F","Добавьте ник и нажмите «Войти». Сверьте имя на сайте. Скин и подпись зависят от указанного ника. Выделите карточки для действий с группой.","Все аккаунты");
        jump("Игры","Библиотека","Кнопка «Играть» в карточке запускает выбранную игру. Для входа самого Player откройте «…» в библиотеке и выберите текущий вход приложения.","Игры");
        jump("Игра и друзья","Ctrl + J","Выберите пару или основной аккаунт. Отправьте и примите запросы на сайте. При ошибке 429 дождитесь снятия ограничения.","Вместе");
        jump("Ферма","Ctrl + Z для отмены","Назначайте задачи, отмечайте дни и отслеживайте цели вручную. Время в игре учитывается только для подтверждённого запуска через Orbit.",FarmTab);
        jump("Окна Player","Ctrl + 2","На вкладке «В игре» замок защищает окно от изменений. Разрешите управление только нужному Player. Стрелка меняет размер. «Сравнить фон» проверит экономию на одном окне.","В игре");
        jump("Нагрузка","Ctrl + 3 монитор    ·    Ctrl + 4 история","Тест игры и история находятся рядом с монитором. Чтобы открыть мини-окно поверх игры, нажмите Ctrl + M.","Нагрузка");
        Gap(guide.Body,Wrapped("Roblox запрещает сторонним программам запускать несколько клиентов на одном ПК и играть за пользователя. Orbit не связан с Roblox. Не передавайте содержимое %LOCALAPPDATA%\\OrbitRoblox другим людям.",13,"#FFD299"),14);
        var close=Btn("Закрыть",guide.Close);close.IsCancel=true;close.HorizontalAlignment=HorizontalAlignment.Right;
        Gap(guide.Body,close,16);guide.ShowDialog();
    }
}
