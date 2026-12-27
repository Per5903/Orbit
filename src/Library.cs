using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

partial class Orbit {
    void Games(){
        // Built-ins are virtual entries. Preserve a matching saved title and its group.
        var games=new List<Game>();
        foreach(string id in new[]{Bee,"1818"})
            games.Add(data.Games.FirstOrDefault(g=>g.Id==id)??new Game{Id=id,Title=PlaceLabel(data,id)});
        games.AddRange(data.Games.Where(g=>g.Id!=Bee&&g.Id!="1818"));
        sub.Text=data.Profiles.Count>0?"Выберите игру и аккаунт для запуска в Player":"Для запуска будет использован текущий вход Roblox Player";
        var featured=new UniformGrid{Columns=2,Margin=new Thickness(-6,0,-6,0)};
        foreach(var game in games.Take(2))featured.Children.Add(LibraryFeatured(game));
        var section=new StackPanel();
        section.Children.Add(featured);
        if(games.Count>2)Gap(section,T("Сохранённые игры",17,White,true),22,12);
        cards.Children.Add(section);
        foreach(var game in games.Skip(2)){
            var line=new DockPanel();
            var icon=Box(Icon(GlyphFor("Игры"),20,"#C5B6FF"),"#332D4D",11,10);
            icon.Margin=new Thickness(0,0,14,0);Put(line,icon,Dock.Left);
            var actions=Row(LibraryPlayButton(game,false),LibraryMenuButton(game));
            actions.Margin=new Thickness(12,0,0,0);Put(line,actions,Dock.Right);
            line.Children.Add(LibraryCaption(game,false));
            Gap(cards,Framed(line,PanelBg,16,14,"#2A2D3A"),0,game==games.Last()?0:10);
        }
    }
    StackPanel LibraryCaption(Game game,bool featured){
        var name=T(game.Title,featured?20:16,White,true);name.ToolTip=game.Title;
        var id=T("Place ID   "+game.Id+(String.IsNullOrEmpty(game.Group)?"":"    ·    "+game.Group),13,Muted);
        id.ToolTip=id.Text;return Col(name,id);
    }
    FrameworkElement LibraryFeatured(Game game){
        bool honey=game.Id==Bee;
        var panel=new Grid{Height=135};
        var art=new Image{Source=LibrarySymbol(honey),HorizontalAlignment=HorizontalAlignment.Right,
            VerticalAlignment=VerticalAlignment.Center,Width=121,IsHitTestVisible=false};
        panel.Children.Add(art);
        var text=new DockPanel{LastChildFill=false};
        var caption=LibraryCaption(game,true);caption.Margin=new Thickness(0,6,104,0);
        Put(text,caption,Dock.Top);
        var launch=Row(LibraryPlayButton(game,true),LibraryMenuButton(game));
        Put(text,launch,Dock.Bottom);panel.Children.Add(text);
        panel.SizeChanged+=delegate{
            bool compact=panel.ActualWidth<366;
            art.Width=compact?87:121;art.VerticalAlignment=compact?VerticalAlignment.Top:VerticalAlignment.Center;
            caption.Margin=new Thickness(0,6,compact?82:115,0);
            ((TextBlock)caption.Children[0]).FontSize=compact?17:20;
        };
        var card=Framed(panel,PanelBg,20,16,honey?"#463B68":"#264947");
        card.Background=new LinearGradientBrush(Tint(honey?"#231E37":"#162529",255),Tint(honey?"#35295B":"#1E4243",255),20);
        card.Margin=new Thickness(6,0,6,0);return card;
    }
    static DrawingImage LibrarySymbol(bool honey){
        var drawing=new DrawingGroup();
        using(var dc=drawing.Open()){
            dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,128,128));
            string color=honey?Accent:Mint;
            dc.DrawEllipse(new RadialGradientBrush(Tint(color,85),Tint(color,0)),null,new Point(64,64),64,64);
            if(honey){
                var hex=Geometry.Parse("M 0,-16 L 14,-8 14,8 0,16 -14,8 -14,-8 Z");
                for(int i=0;i<7;i++){
                    double a=Math.PI*i/3;
                    dc.PushTransform(new TranslateTransform(64+(i==6?0:32*Math.Cos(a)),64+(i==6?0:32*Math.Sin(a))));
                    var fill=new LinearGradientBrush(Tint(i==6?"#FFF0C8":"#DECEFF",255),Tint(i==6?"#F4A54C":"#835EDE",250),70);
                    dc.DrawGeometry(fill,null,hex);dc.Pop();
                }
            }else{
                var baseTile=Geometry.Parse("M 64,20 L 120,48 64,76 8,48 Z");
                var cross=Geometry.Parse("M 64,34 L 78,41 63,48 78,55 64,62 50,55 35,62 21,55 36,48 21,41 35,34 50,41 Z");
                for(int layer=2;layer>=0;layer--){
                    dc.PushTransform(new TranslateTransform(0,layer*14));
                    dc.DrawGeometry(new LinearGradientBrush(Tint("#78F4D6",255),Tint("#238172",255),75),null,baseTile);
                    if(layer==0){dc.PushTransform(new TranslateTransform(14,0));dc.DrawGeometry(B("#D1FFF3"),null,cross);dc.Pop();}
                    dc.Pop();
                }
            }
        }
        var image=new DrawingImage(drawing);image.Freeze();return image;
    }
    Button LibraryPlayButton(Game game,bool featured){
        bool profile=data.Profiles.Count>0;
        var button=LabelButton(profile?"\uE716":"\uE768",profile?"Выбрать аккаунт":"Играть в Player",delegate{
            if(profile)LibraryProfiles(game);else OpenNative(game.Id);
        },featured?(game.Id==Bee?Accent:Mint):"#352D50",featured?"#18142B":"#E3D8FF");
        return button;
    }
    Button LibraryMenuButton(Game game){
        return IconButton("\uE712","Действия с игрой",()=>LibraryMenu(game),"#452D2E3D",White,17);
    }
    IEnumerable<Profile> LibraryMatches(Game game,string query){
        return data.Profiles.Where(p=>(p.Name+" "+p.Group).IndexOf(query.Trim(),StringComparison.OrdinalIgnoreCase)>=0)
            .OrderByDescending(p=>!String.IsNullOrEmpty(game.Group)&&String.Equals(p.Group,game.Group,StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(p=>p.Star).ThenByDescending(p=>p.Used).ThenBy(p=>p.Name);
    }
    void LibraryProfiles(Game game){
        var form=new Form(this,game.Title,"Нажмите «Играть» рядом с нужным аккаунтом. Orbit откроет Player со входом из этой карточки.");
        var field=form.Input("Поиск по нику или группе","",60);
        var rows=new StackPanel();Gap(form.Body,rows,10);
        const int size=6;
        int offset=0;
        Action refresh=null;
        refresh=delegate{
            BeginSkinView();rows.Children.Clear();
            var results=LibraryMatches(game,field.Text).ToList();
            if(results.Count==0)Gap(rows,T("Аккаунты не найдены",14,Muted),12);
            foreach(var p in results.Skip(offset).Take(size)){
                var line=new DockPanel();
                var avatar=Avatar(p,36);avatar.Margin=new Thickness(0,0,11,0);Put(line,avatar,Dock.Left);
                var play=LabelButton("\uE768","Играть",delegate{
                    if(PlayingBusy()){form.Warn("Завершите текущую операцию или снимите паузу.");return;}
                    if(!data.Profiles.Contains(p)||Storage.Place(game.Id)!=game.Id||String.IsNullOrEmpty(game.Id)){
                        form.Warn("Проверьте аккаунт и Place ID игры.");return;
                    }
                    form.Close();StartCard(p,game.Id);
                },"#352D50","#E3D8FF");
                System.Windows.Automation.AutomationProperties.SetName(play,"Играть с @"+p.Name);
                Put(line,play,Dock.Right);
                line.Children.Add(Col(T("@"+p.Name,14,White,true),T(String.IsNullOrEmpty(p.Group)?"Без группы":p.Group,12,Muted)));
                Gap(rows,line,7,5);
            }
            if(results.Count<=size)return;
            var back=Btn("←",delegate{offset-=size;refresh();});back.IsEnabled=offset>0;
            var next=Btn("→",delegate{offset+=size;refresh();});next.IsEnabled=offset+size<results.Count;
            Gap(rows,Split(T((offset+1)+"–"+Math.Min(offset+size,results.Count)+" из "+results.Count,13,Muted),Row(back,next)),10);
        };
        form.Closed+=delegate{if(tab=="Игры")BeginSkinView();else if(tab=="Обзор")Draw();};
        field.TextChanged+=delegate{offset=0;refresh();};refresh();
        var cancel=Btn("Отмена",form.Close);cancel.IsCancel=true;cancel.HorizontalAlignment=HorizontalAlignment.Right;
        Gap(form.Body,cancel,15);form.ShowDialog();
    }
    void LibraryMenu(Game game){
        bool builtin=game.Id==Bee||game.Id=="1818";
        var form=new Form(this,game.Title,"Place ID   "+game.Id);
        if(data.Profiles.Count>0)Gap(form.Body,Btn("Играть с текущим входом Player",delegate{form.Close();OpenNative(game.Id);}),14);
        Gap(form.Body,Btn("Копировать Place ID",delegate{Clipboard.SetText(game.Id);form.Close();notice.Text="Place ID скопирован."; }),8);
        if(data.Games.Contains(game)){
            Gap(form.Body,Btn(String.IsNullOrEmpty(game.Group)?"Настроить группу":"Группа   ·   "+game.Group,delegate{
                form.Close();LibraryGroup(game);
            }),8);
            Gap(form.Body,Btn(builtin?"Сбросить настройки игры":"Удалить из библиотеки",delegate{
                if(!form.Confirm(builtin?"Удалить сохранённую запись? Встроенная игра останется в библиотеке.":"Удалить игру из библиотеки?"))return;
                LibraryChange(game,null);form.Close();Draw();
            },"#412535","#FFB3C4"),16);
        }
        var close=Btn("Закрыть",form.Close);close.IsCancel=true;Gap(form.Body,close,16);form.ShowDialog();
    }
    void LibraryGroup(Game game){
        var form=new Form(this,"Группа для игры","При выборе аккаунта участники этой группы будут в начале списка.");
        var groups=data.Profiles.Select(p=>p.Group).Where(g=>!String.IsNullOrWhiteSpace(g)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(g=>g).ToList();
        if(groups.Count==0)Gap(form.Body,Wrapped("Укажите группу в настройках аккаунта."),16);
        foreach(string name in groups){
            bool match=String.Equals(game.Group,name,StringComparison.OrdinalIgnoreCase);
            Gap(form.Body,Btn((match?"✓   ":"")+name,delegate{LibraryChange(game,name);form.Close();Draw();},match?"#352D50":Line),9);
        }
        if(!String.IsNullOrEmpty(game.Group))Gap(form.Body,Btn("Убрать группу",delegate{LibraryChange(game,"");form.Close();Draw();}),16);
        var close=Btn("Закрыть",form.Close);close.IsCancel=true;Gap(form.Body,close,14);form.ShowDialog();
    }
    void LibraryChange(Game game,string groupName){
        var next=data.CopyProfiles();
        next.Games=new List<Game>(data.Games);
        int index=next.Games.IndexOf(game);
        if(index<0)return;
        if(groupName==null)next.Games.RemoveAt(index);
        else next.Games[index]=new Game{Title=game.Title,Id=game.Id,Group=groupName};
        Storage.Save(next);
        data.Games=next.Games;
    }
}
