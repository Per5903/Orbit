using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

partial class Orbit {
    readonly Dictionary<string,Version> partyBuilds=new Dictionary<string,Version>();
    bool readingBuilds;
    internal static Dictionary<string,Version> SelectedBuilds(List<Profile> roster,Dictionary<string,Version> choices){
        return roster.Where(x=>choices.ContainsKey(x.Key)&&choices[x.Key]!=null).ToDictionary(x=>x.Key,x=>choices[x.Key]);
    }
    async void SelectPartyBuilds(){
        if(Isolated||readingBuilds||PlayingBusy()||closedApp||seen.Count!=0||gpoGroup.Active)return;
        var roster=Roster(data);
        if(!ValidRoster(roster))return;
        readingBuilds=true;
        try{
            notice.Text="Проверяем цифровые подписи установленных сборок Player…";
            var alternatives=await Task.Run(()=>PlayerTarget.OtherBuilds());
            if(closedApp||PlayingBusy()||tab!=FiveTab||seen.Count!=0||gpoGroup.Active||!roster.SequenceEqual(Roster(data)))return;
            if(alternatives.Length==0){
                partyBuilds.Clear();Draw();notice.Text="Других подписанных сборок текущей версии нет. Используется стандартный Player.";return;
            }
            notice.Text="";
            var dialog=new Form(this,"Версии Player","Если Roblox при смене аккаунта запускает обновление, выберите кнопкой сборку, которую он открывал для этой карточки. Выбор действует на один запуск. Обновления останутся включены.");
            var draft=new Dictionary<string,Version>();
            foreach(var member in roster){
                Version chosen;
                int index=partyBuilds.TryGetValue(member.Key,out chosen)?Array.IndexOf(alternatives,chosen):-1;
                Button button=null;
                Action show=delegate{
                    if(index<0){draft.Remove(member.Key);button.Content="Авто";}
                    else{draft[member.Key]=alternatives[index];button.Content=alternatives[index].ToString();}
                };
                button=Btn("",delegate{index++;if(index>=alternatives.Length)index=-1;show();},"#403762","#F2EBFF");
                button.MinWidth=164;show();
                var label=T("@"+member.Name,13,White,true);label.VerticalAlignment=VerticalAlignment.Center;
                label.TextTrimming=TextTrimming.CharacterEllipsis;label.ToolTip=label.Text;
                Gap(dialog.Body,Split(label,button),9);
            }
            if(!dialog.Run(()=>true,"Применить")||closedApp||PlayingBusy()||seen.Count!=0||!roster.SequenceEqual(Roster(data)))return;
            partyBuilds.Clear();foreach(var pair in draft)partyBuilds.Add(pair.Key,pair.Value);
            Draw();notice.Text=partyBuilds.Count==0?"Выбран стандартный Player.":"Выбор сборок действует до старта группы или закрытия Orbit.";
        }catch(Exception){if(!closedApp)notice.Text="Не удалось проверить версии. Закройте установщик и повторите.";}
        finally{readingBuilds=false;}
    }
}