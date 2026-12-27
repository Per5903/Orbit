using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

partial class Orbit {
    Border WelcomeStep(string number,string heading,string body){
        var badge=Box(T(number,12,"#D0BFFF",true),"#342A51",0,7);
        badge.Padding=new Thickness(8,4,8,4);
        var note=Wrapped(body,13,"#BDBDCF");
        var panel=new StackPanel();
        panel.Children.Add(Row(badge,T(heading,15,White,true)));
        Gap(panel,note,11);
        var card=Framed(panel,PanelBg,16,13);
        card.Margin=new Thickness(5,0,5,0);
        return card;
    }
    void Welcome(){
        sub.Text="Менеджер профилей Roblox";
        views.Visibility=add.Visibility=Visibility.Collapsed;
        var scene=new Grid{MinHeight=196};
        scene.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(59,GridUnitType.Star)});
        scene.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(41,GridUnitType.Star)});
        var art=new Image{Source=OverviewPlanet(),Stretch=Stretch.Uniform,IsHitTestVisible=false,MaxHeight=218};
        Grid.SetColumn(art,1);scene.Children.Add(art);
        var copy=new StackPanel{Margin=new Thickness(24,18,4,18),VerticalAlignment=VerticalAlignment.Center};
        copy.Children.Add(Row(Icon("\uE72E",14,Mint),T("Локально на этом ПК",13,Mint,true)));
        Gap(copy,T("Первый профиль",27,White,true),6,4);
        copy.Children.Add(Wrapped("Добавьте ник своего аккаунта. Пароль вводите только на сайте Roblox.",14,"#D0CBE1"));
        var start=LabelButton("\uE710","Добавить аккаунт",Add,"#7057EE");
        var hints=Btn("Как пользоваться",Help,"#3B335A","#EFEAFF");
        Gap(copy,Row(start,hints),16);
        scene.Children.Add(copy);
        var hero=Framed(scene,PanelBg,0,16,"#433862");
        hero.Background=new LinearGradientBrush(Tint("#211D34",255),Tint("#30244E",255),12);
        cards.Children.Add(hero);
        var grid=new UniformGrid{Columns=3,Rows=1,Margin=new Thickness(-5,14,-5,14)};
        grid.Children.Add(WelcomeStep("01","Вход","Нажмите «Войти» в карточке. Сверьте ник на сайте и завершите проверку Roblox."));
        grid.Children.Add(WelcomeStep("02","Запуск","Выберите игру и нажмите «Играть». Для смены аккаунта закройте текущий Player."));
        grid.Children.Add(WelcomeStep("03","Экономия","Разрешите управление через замок в разделе «Окна Player». Активная игра сохраняет приоритет."));
        cards.Children.Add(grid);
        var privacy=Wrapped(data.ShowSkins?"Миниатюры загружаются с Roblox по никам. Это можно отключить.":"Сейчас видны только инициалы. Для загрузки скинов Orbit отправит ники в Roblox.",13,Muted);
        privacy.Margin=new Thickness(0,0,14,0);
        cards.Children.Add(Framed(Split(privacy,LabelButton("\uE77B","Скины",SkinOptions,Line,"#D5C9FF")),"#161720",13,12));
    }
}
