using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

// Only these three fields travel with the encrypted catalog. A key can outlive
// a deleted profile. It must never be rebound by matching a nickname.
public sealed class SavedRoster {
    public string Name="",Place="";
    public List<string> Keys=new List<string>();
    internal SavedRoster Copy(){return new SavedRoster{Name=Name,Place=Place,Keys=new List<string>(Keys)};}
    internal static bool SafeName(string text){
        return !String.IsNullOrWhiteSpace(text)&&text.Length<=48&&text==text.Trim()&&
            !Storage.Sensitive(text)&&Regex.IsMatch(text,@"\A[\p{L}\p{Nd}][\p{L}\p{M}\p{Nd} _()\-–—]*\z")&&
            !Regex.IsMatch(text,@"[a-zA-Z0-9_-]{24,}");
    }
    internal static bool ValidKey(string key){
        Guid id;
        return key!=null&&key.Length==32&&Guid.TryParseExact(key,"N",out id)&&id!=Guid.Empty;
    }
    internal bool Safe(){
        return SafeName(Name)&&!String.IsNullOrEmpty(Place)&&Storage.Place(Place)==Place&&
            Keys!=null&&Keys.Count>=2&&Keys.Count<=Orbit.GroupLimit&&Keys.All(ValidKey)&&
            Keys.Distinct(StringComparer.OrdinalIgnoreCase).Count()==Keys.Count;
    }
    internal static List<SavedRoster> ReadSafe(List<SavedRoster> source){
        var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return (source??new List<SavedRoster>()).Where(r=>r!=null&&r.Safe()&&names.Add(r.Name)).ToList();
    }
}

partial class Orbit {
    // Missing keys stay in their original positions for repair in the editor.
    static List<Profile> RosterSlots(Catalog db,IEnumerable<string> keys){
        var byKey=db.Profiles.Where(p=>p!=null&&SavedRoster.ValidKey(p.Key))
            .GroupBy(p=>p.Key,StringComparer.OrdinalIgnoreCase).Where(g=>g.Count()==1)
            .ToDictionary(g=>g.Key,g=>g.Single(),StringComparer.OrdinalIgnoreCase);
        return keys.Select(k=>k!=null&&byKey.ContainsKey(k)?byKey[k]:null).ToList();
    }
    static List<Profile> RequireRoster(Catalog db,SavedRoster item){
        if(!SavedRoster.SafeName(item.Name))
            throw new ArgumentException("Введите название до 48 знаков. Используйте буквы, цифры, пробелы, скобки и дефис.");
        if(String.IsNullOrEmpty(item.Place)||Storage.Place(item.Place)!=item.Place)
            throw new ArgumentException("Выберите игру из списка или укажите числовой Place ID.");
        if(!item.Safe())throw new ArgumentException("Выберите от 2 до "+GroupLimit+" разных карточек.");
        var slots=RosterSlots(db,item.Keys);
        if(slots.Any(p=>p==null))throw new ArgumentException("Карточка недоступна. Замените её в составе.");
        if(!ValidRoster(slots))throw new ArgumentException("Проверьте ники участников. Они должны быть разными.");
        return slots;
    }
    static int RosterIndex(Catalog db,SavedRoster original){
        int index=db.SavedRosters.IndexOf(original);
        if(index<0)throw new ArgumentException("Состав изменился. Откройте список заново.");
        return index;
    }
    // Commit the snapshot first. On a failed write even the active selection
    // and references held by other views remain untouched.
    static void StoreRoster(Catalog db,SavedRoster original,SavedRoster edit,Action<Catalog> write){
        int index=original==null?-1:RosterIndex(db,original);
        var next=db.CopyProfiles();
        if(edit==null){
            if(index<0)throw new ArgumentException("Выберите состав.");
            next.SavedRosters.RemoveAt(index);
        }else{
            var slots=RequireRoster(db,edit);
            if(db.SavedRosters.Any(r=>r!=original&&String.Equals(r.Name,edit.Name,StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException("Такое название уже есть. Выберите другое.");
            var record=new SavedRoster{Name=edit.Name,Place=edit.Place,Keys=slots.Select(p=>p.Key).ToList()};
            if(index<0)next.SavedRosters.Add(record);else next.SavedRosters[index]=record;
        }
        write(next);
        db.SavedRosters=next.SavedRosters;
    }
    static void ApplyRoster(Catalog db,SavedRoster item,Action<Catalog> write){
        RosterIndex(db,item);
        var slots=RequireRoster(db,item);
        var next=db.CopyProfiles();
        next.FivePlace=item.Place;
        next.FiveKeys=slots.Select(p=>p.Key).ToList();
        write(next);
        db.FivePlace=next.FivePlace;db.FiveKeys=next.FiveKeys;
    }
    bool CanEditRosters(){
        return !closedApp&&!closingPrompt&&!deletingShared&&!PlayingBusy()&&!gpoGroup.Active;
    }
    Button RosterLibraryButton(){
        var open=LabelButton("\uE8B7","Составы",OpenRosterLibrary,"#3B3452","#E6DDFF");
        open.IsEnabled=CanEditRosters();
        open.ToolTip="Сохранённые группы, порядок игроков и игра";
        return open;
    }
    static void WriteRosterCatalog(Catalog next){
        try{Storage.Save(next);}
        catch(Exception ex){throw new InvalidOperationException("Не удалось сохранить каталог. Составы остались без изменений.",ex);}
    }
    static Button RosterAction(string title,Action click,string color=Line){
        var button=Btn(title,click,color);
        button.FontSize=13;button.Padding=new Thickness(10,6,10,6);
        return button;
    }
    void OpenRosterLibrary(){
        if(!CanEditRosters())return;
        var f=new Form(this,"Составы","Первый игрок становится лидером. Выбор состава меняет карточки и игру без запуска Player.");
        f.Width=590;
        var rows=new StackPanel();
        Action refresh=null;
        refresh=delegate{
            rows.Children.Clear();
            if(data.SavedRosters.Count==0)
                Gap(rows,Wrapped("Сохраните текущий состав или выберите от 2 до "+GroupLimit+" карточек из каталога."),12);
            foreach(var item in data.SavedRosters){
                var slots=RosterSlots(data,item.Keys);
                bool ready=ValidRoster(slots);
                var title=T(item.Name,16,White,true);title.ToolTip=title.Text;
                var use=RosterAction("Выбрать",delegate{
                    if(!CanEditRosters()||partyMembers.Count!=0){f.Warn("Сначала завершите текущую группу и отключите её экономию.");return;}
                    ApplyRoster(data,item,WriteRosterCatalog);
                    ClearPartySettings();
                    f.Close();Draw();notice.Text="Выбран состав «"+item.Name+"». Проверьте игру и лидера перед запуском.";
                },"#6952DF");
                use.IsEnabled=ready&&partyMembers.Count==0;
                use.ToolTip=partyMembers.Count==0?"Применить порядок и игру":"Сначала снимите экономию текущей группы";
                var body=Col(Split(title,use),Wrapped(PlaceLabel(data,item.Place)+"   ·   "+slots.Count+" / "+GroupLimit,13,Mint));
                Gap(body,Wrapped(String.Join("  →  ",slots.Select(p=>p==null?"[карточка удалена]":"@"+p.Name)),13),5);
                if(!ready)Gap(body,Wrapped("Замените отсутствующие или повторяющиеся карточки через «Изменить».",12,"#FFCA90"),6);
                var edit=RosterAction("Изменить",delegate{if(EditRoster(f,item,false,false))refresh();});
                var copy=RosterAction("Дублировать",delegate{if(EditRoster(f,item,true,false))refresh();});
                var rename=RosterAction("Переименовать",delegate{if(EditRoster(f,item,false,true))refresh();});
                rename.IsEnabled=ready;
                var remove=RosterAction("Удалить",delegate{
                    if(!f.Confirm("Удалить состав «"+item.Name+"»? Карточки, входы и текущий выбор сохранятся.")||!CanEditRosters())return;
                    StoreRoster(data,item,null,WriteRosterCatalog);refresh();
                },"#492D3C");
                Gap(body,Row(edit,copy,rename,remove),10);
                Gap(rows,Framed(body,PanelBg,12,12),10);
            }
        };
        var add=Btn("＋  Новый состав",delegate{if(EditRoster(f,null,false,false))refresh();},"#6952DF");
        var close=Btn("Закрыть",f.Close);close.IsCancel=true;
        Gap(f.Body,Split(add,close),16);f.Body.Children.Add(rows);
        Gap(f.Body,Wrapped("В составе остаются только название, порядок карточек и Place ID. При выборе сбрасываются временные приглашения и код приватки.",12),12);
        refresh();f.ShowDialog();
    }
    bool EditRoster(Form owner,SavedRoster original,bool duplicate,bool rename){
        if(!CanEditRosters())return false;
        var draft=original==null?new SavedRoster{Place=FivePlace,Keys=Roster(data).Select(p=>p.Key).ToList()}:original.Copy();
        if(duplicate)draft.Name=draft.Name.Substring(0,Math.Min(40,draft.Name.Length)).TrimEnd()+" (копия)";
        var caption=rename?"Переименовать состав":duplicate?"Копия состава":original==null?"Новый состав":"Изменить состав";
        var f=new Form(owner,caption,rename?"Игра и участники сохранятся.":"Первое место занимает лидер. Стрелками измените порядок запуска.");
        f.Width=560;
        var name=f.Input("Название",draft.Name,256);
        name.ToolTip="До 48 знаков. Не вставляйте пароли или коды серверов.";
        PreventSecretPaste(f,name,true);
        TextBox place=null;
        if(!rename){
            place=Field(draft.Place,128);place.Width=176;
            PreventSecretPaste(f,place,false);
            AutomationProperties.SetName(place,"Place ID");
            var game=new ComboBox{Height=36,MaxDropDownHeight=240,VerticalContentAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,9,0)};
            AutomationProperties.SetName(game,"Игра из каталога");
            var choices=data.Games.Select(g=>g.Id).Concat(new[]{Bee,GpoPlace,"1818",draft.Place})
                .Where(id=>!String.IsNullOrEmpty(id)&&Storage.Place(id)==id).Distinct().ToList();
            foreach(string id in choices)game.Items.Add(new ComboBoxItem{Content=PlaceLabel(data,id),ToolTip="Place ID   "+id});
            game.SelectedIndex=choices.IndexOf(draft.Place);
            game.SelectionChanged+=delegate{if(game.SelectedIndex>=0)place.Text=choices[game.SelectedIndex];};
            place.TextChanged+=delegate{game.SelectedIndex=choices.IndexOf(place.Text);};
            Gap(f.Body,T("Игра или Place ID",13,Muted),12,5);
            f.Body.Children.Add(Split(game,place));
            EditRosterMembers(f,draft);
        }
        return f.Run(delegate{
            if(!CanEditRosters()){f.Warn("Сейчас состав изменить нельзя. Завершите запуск группы.");return false;}
            draft.Name=name.Text.Trim();
            if(place!=null)draft.Place=place.Text.Trim();
            try{
                if(original!=null)RosterIndex(data,original);
                StoreRoster(data,duplicate?null:original,draft,WriteRosterCatalog);
                return true;
            }catch(ArgumentException error){f.Warn(error.Message);return false;}
        },duplicate?"Создать копию":"Сохранить");
    }
    void EditRosterMembers(Form f,SavedRoster draft){
        var rows=new StackPanel();
        var count=T("",13,Muted,true);
        var picker=new ComboBox{Height=36,MaxDropDownHeight=240,VerticalContentAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,9,0)};
        AutomationProperties.SetName(picker,"Карточка из каталога");
        picker.ToolTip="Начните вводить ник без @, чтобы перейти к карточке";
        Action refresh=null;
        var add=RosterAction("Добавить",delegate{
            var choice=picker.SelectedItem as ComboBoxItem;
            if(choice==null||draft.Keys.Count>=GroupLimit)return;
            draft.Keys.Add((string)choice.Tag);refresh();
        },"#403762");
        refresh=delegate{
            rows.Children.Clear();picker.Items.Clear();
            var slots=RosterSlots(data,draft.Keys);
            count.Text="Порядок запуска   ·   "+slots.Count+" / "+GroupLimit;
            for(int i=0;i<slots.Count;i++){
                int index=i;
                var p=slots[index];
                var label=T((index==0?"Лидер":"   "+(index+1))+"     "+(p==null?"Карточка удалена":"@"+p.Name),14,
                    p==null?"#FFCA90":index==0?Mint:White,true);
                label.ToolTip=label.Text;
                Action<int> move=to=>{
                    string key=draft.Keys[index];draft.Keys.RemoveAt(index);draft.Keys.Insert(to,key);refresh();
                };
                var up=RosterAction("↑",()=>move(index-1));up.IsEnabled=index>0;
                var down=RosterAction("↓",()=>move(index+1));down.IsEnabled=index+1<slots.Count;
                AutomationProperties.SetName(up,"Выше в составе   "+label.Text);
                AutomationProperties.SetName(down,"Ниже в составе   "+label.Text);
                var remove=RosterAction("Убрать",delegate{draft.Keys.RemoveAt(index);refresh();});
                Gap(rows,Framed(Split(label,Row(up,down,remove)),PanelBg,7,9),5);
            }
            foreach(var p in data.Profiles.Where(x=>!draft.Keys.Contains(x.Key,StringComparer.OrdinalIgnoreCase))){
                var option=new ComboBoxItem{Content="@"+p.Name,Tag=p.Key};
                TextSearch.SetText(option,p.Name);
                picker.Items.Add(option);
            }
            picker.IsEnabled=add.IsEnabled=picker.Items.Count>0&&slots.Count<GroupLimit;
            if(picker.IsEnabled)picker.SelectedIndex=0;
        };
        Gap(f.Body,count,14,2);f.Body.Children.Add(rows);
        Gap(f.Body,Split(picker,add),9);
        if(data.Profiles.Count<2)Gap(f.Body,Wrapped("Сначала добавьте хотя бы две карточки в разделе «Все аккаунты».",12,"#FFCA90"),8);
        refresh();
    }
}
