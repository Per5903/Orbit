using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

partial class Orbit {
    void IncrementFarm(IList<Profile> list){
        if(list.Any(p=>FarmRecord.Read(p).Amount>=FarmRecord.Max)){
            Warn("Один из счётчиков достиг максимума. Измените его в карточке.");return;
        }
        ChangeFarm(list,p=>p.Work.Amount++,"Счётчик увеличен");
    }
    void MarkFarm(IList<Profile> list,bool value){
        var today=DateTime.Today;
        ChangeFarm(list,p=>p.Work.Mark(today,value),value?"Готово за сегодня":"Отметка снята");
    }
    static ComboBox FlagOptions(Form f,int selected,bool batch){
        Gap(f.Body,T("Статус",13,Muted),14,5);
        var combo=new ComboBox{Height=36,MaxDropDownHeight=210};
        if(batch)combo.Items.Add("Сохранить у каждого");
        foreach(var label in farmStates)combo.Items.Add(label);
        combo.SelectedIndex=batch?0:Math.Max(0,Math.Min(2,selected));
        AutomationProperties.SetName(combo,"Статус");
        f.Body.Children.Add(combo);return combo;
    }
    static TextBox CounterInput(Panel parent,string label,string value){
        var holder=new StackPanel{Margin=new Thickness(0,0,8,0)};
        Gap(holder,T(label,13,Muted),0,5);
        var input=Field(value,21);AutomationProperties.SetName(input,label);
        holder.Children.Add(input);parent.Children.Add(holder);return input;
    }
    void EditFarm(Profile p){
        var work=FarmRecord.Read(p);
        var f=new Form(this,"Задача @"+p.Name,"Счётчик меняется вручную. Статус помогает сортировать профили и не управляет игрой.");
        var task=f.Input("Что сделать",work.Task,80);
        PreventSecretPaste(f,task,false);
        var numbers=new UniformGrid{Columns=2};
        var amount=CounterInput(numbers,"Текущий результат",work.Amount.ToString());
        var goal=CounterInput(numbers,"Цель  ·  0 без цели",work.Goal.ToString());
        PreventSecretPaste(f,amount,false);PreventSecretPaste(f,goal,false);Gap(f.Body,numbers,13);
        var flag=FlagOptions(f,work.Flag,false);
        var local=DateTime.Today;
        var done=new CheckBox{Content="Выполнено за "+local.ToString("dd.MM"),Foreground=B(White),VerticalAlignment=VerticalAlignment.Center,IsChecked=work.Done(FarmRecord.Day(local))};
        Gap(f.Body,Split(done,MarkWeek(work,local)),14);
        var last=p.LastGameUtc==default(DateTime)?"Ещё нет подтверждённых запусков":PlaceLabel(data,p.LastGamePlace)+"   ·   "+p.LastGameUtc.ToLocalTime().ToString("dd.MM.yyyy   HH:mm");
        var summary=Col(Split(T("Запуски через Orbit",13,Muted),T(p.Visits.ToString(),13,White,true)),
            Split(T("Время в игре",13,Muted),T(DurationLabel(p.ActiveSeconds),13,Mint,true)),T(last,12,Muted));
        summary.ToolTip=last;Gap(f.Body,Framed(summary,"#151720",11,10),14);
        var profile=Btn("Профиль",delegate{
            bool edited=task.Text!=work.Task||amount.Text!=work.Amount.ToString()||goal.Text!=work.Goal.ToString()||
                flag.SelectedIndex!=work.Flag||done.IsChecked!=work.Done(FarmRecord.Day(local));
            if(edited&&!f.Confirm("Перейти в профиль и сбросить несохранённые изменения задачи?"))return;
            f.Close();Edit(p);
        });
        f.Run(delegate{
            long current,target;
            if(!FarmRecord.Number(amount.Text,out current)||!FarmRecord.Number(goal.Text,out target)){
                f.Warn("Введите целые числа от 0 до 999 999 999 999 999.");return false;
            }
            if(Storage.Sensitive(task.Text)){f.Warn("Уберите из текста данные входа.");return false;}
            if(local!=DateTime.Today){f.Warn("Уже наступил новый день. Закройте задачу и откройте её ещё раз.");return false;}
            return ChangeFarm(new[]{p},delegate(Profile next){
                next.Work.Task=task.Text.Trim();next.Work.Amount=current;next.Work.Goal=target;
                next.Work.Flag=flag.SelectedIndex;next.Work.Mark(local,done.IsChecked==true);
            },"Задача обновлена");
        },"Сохранить",profile);
    }
    void EditFarmBatch(IList<Profile> list){
        var f=new Form(this,"Изменить выбранные   ·   "+list.Count,"Пустые поля сохранят прежние значения. Чтобы обнулить цель или счётчик, введите 0. Отметки по дням сохранятся.");
        var task=f.Input("Общая задача","",80);PreventSecretPaste(f,task,false);
        var numbers=new UniformGrid{Columns=2};
        var amount=CounterInput(numbers,"Задать результат","");var goal=CounterInput(numbers,"Задать цель","");
        PreventSecretPaste(f,amount,false);PreventSecretPaste(f,goal,false);Gap(f.Body,numbers,13);
        var flag=FlagOptions(f,0,true);
        var groupField=f.Input("Перенести в группу","",40);PreventSecretPaste(f,groupField,false);
        var ungroup=new CheckBox{Content="Убрать из группы",Foreground=B(White)};
        ungroup.Click+=delegate{groupField.IsEnabled=ungroup.IsChecked!=true;};Gap(f.Body,ungroup,10);
        f.Run(delegate{
            bool setResult=!String.IsNullOrWhiteSpace(amount.Text),setGoal=!String.IsNullOrWhiteSpace(goal.Text);
            string titleText=task.Text.Trim(),to=ungroup.IsChecked==true?"":groupField.Text.Trim();
            bool setGroup=to!=""||ungroup.IsChecked==true;
            int state=flag.SelectedIndex-1;
            if(!setResult&&!setGoal&&!setGroup&&titleText==""&&state<0){f.Warn("Укажите хотя бы одно изменение.");return false;}
            if(Storage.Sensitive(titleText)||Storage.Sensitive(to)){f.Warn("Уберите из текста данные входа.");return false;}
            long current,target;
            if(!FarmRecord.Number(amount.Text,out current)||!FarmRecord.Number(goal.Text,out target)){
                f.Warn("Введите целые числа от 0 до 999 999 999 999 999.");return false;
            }
            return ChangeFarm(list,delegate(Profile next){
                if(setGroup)next.Group=to;
                if(titleText!="")next.Work.Task=titleText;
                if(state>=0)next.Work.Flag=state;
                if(setResult)next.Work.Amount=current;
                if(setGoal)next.Work.Goal=target;
            },"Выбранные карточки обновлены");
        },"Применить");
    }
}
