using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

sealed class SkinBank : IDisposable {
    class Stored {
        public BitmapSource Picture;
        public DateTime Check;
        public long Order;
    }
    class Demand {
        public SkinApi.Item Item;
        public Action<BitmapSource> Show;
    }
    readonly SkinApi api;
    readonly Dictionary<string,Stored> pictures=new Dictionary<string,Stored>();
    readonly Dictionary<string,Demand> views=new Dictionary<string,Demand>();
    readonly HashSet<string> force=new HashSet<string>();
    readonly Dispatcher dispatcher=Dispatcher.CurrentDispatcher;
    long order;
    bool running,disposed,scheduled;
    public bool Paused;
    public bool Cooling {get{return api.Cooling;}}
    public SkinBank(string folder){api=new SkinApi(folder);}
    public void BeginView(){views.Clear();}
    public void ReleaseHidden(){BeginView();pictures.Clear();force.Clear();Paused=true;}
    public void Forget(Profile p){
        foreach(var b in new[]{true,false}){
            var i=new SkinApi.Item(p,b);
            pictures.Remove(i.Id);views.Remove(i.Id);force.Remove(i.Id);
        }
        api.Remove(p);
    }
    public void Refresh(){
        foreach(var id in views.Keys){force.Add(id);pictures.Remove(id);}
        Schedule();
    }
    public void Show(Profile p,bool body,Action<BitmapSource> paint){
        Guid guid;
        if(!Storage.Valid(p.Name)||!Guid.TryParseExact(p.Key,"N",out guid))return;
        var item=new SkinApi.Item(p,body);
        Demand target;
        if(!views.TryGetValue(item.Id,out target)){
            target=new Demand{Item=item};views.Add(item.Id,target);
        }
        target.Show+=paint;
        Stored saved;
        if(pictures.TryGetValue(item.Id,out saved)){
            saved.Order=++order;
            if(saved.Picture!=null)paint(saved.Picture);
            if(saved.Check>DateTime.UtcNow)return;
        }
        Schedule();
    }
    void Schedule(){
        if(disposed||scheduled||running)return;
        scheduled=true;
        dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(Load));
    }
    bool Need(string id){
        Stored entry;
        return !pictures.TryGetValue(id,out entry)||entry.Check<=DateTime.UtcNow;
    }
    void Save(string id,BitmapSource src,int minutes){
        if(!views.ContainsKey(id))return;
        Stored previous;
        if(src==null&&pictures.TryGetValue(id,out previous))src=previous.Picture;
        pictures[id]=new Stored{Picture=src,Check=DateTime.UtcNow.AddMinutes(minutes),Order=++order};
        Demand d;
        if(src!=null&&views.TryGetValue(id,out d))d.Show(src);
    }
    async void Load(){
        scheduled=false;
        if(running||disposed)return;
        running=true;
        var batch=views.Values.Select(x=>x.Item).Where(i=>Need(i.Id)).Take(50).ToList();
        try{
            if(batch.Count==0)return;
            var cached=await Task.Run(()=>batch.ToDictionary(i=>i.Id,i=>api.Local(i)));
            if(disposed)return;
            var missing=new List<SkinApi.Item>();
            foreach(var item in batch){
                if(!views.ContainsKey(item.Id))continue;
                var local=cached[item.Id];bool refresh=force.Remove(item.Id);
                if(local!=null)Save(item.Id,local.Image,local.Stale||refresh?10:720);
                if((local==null||local.Stale||refresh)&&views.ContainsKey(item.Id))missing.Add(item);
            }
            if(missing.Count>0&&!Paused&&!api.Cooling){
                await Task.Delay(150);
                if(disposed)return;
                missing.RemoveAll(i=>!views.ContainsKey(i.Id));
                if(missing.Count>0&&!Paused){
                    var found=await Task.Run(()=>api.Remote(missing));
                    if(disposed)return;
                    foreach(var item in missing){
                        BitmapSource src;
                        if(found.TryGetValue(item.Id,out src))Save(item.Id,src,720);
                        else Save(item.Id,null,10);
                    }
                }
            }
            foreach(var item in missing)if(Need(item.Id))Save(item.Id,null,10);
        }catch{
            if(!disposed)foreach(var i in batch)Save(i.Id,null,10);
        }finally{
            running=false;
            if(!disposed){
                foreach(string id in pictures.OrderBy(x=>x.Value.Order).Where(x=>!views.ContainsKey(x.Key)).Take(Math.Max(0,pictures.Count-96)).Select(x=>x.Key).ToArray())pictures.Remove(id);
                if(views.Keys.Any(Need))Schedule();
            }
        }
    }
    public void Dispose(){
        disposed=true;api.Dispose();views.Clear();pictures.Clear();force.Clear();
    }
}

partial class Orbit {
    SkinBank skins;
    bool skinPreview;
    readonly Dictionary<string,BitmapSource> previews=new Dictionary<string,BitmapSource>();
    void BeginSkinView(){
        if(skins!=null){skins.BeginView();skins.Paused=pausedByUser||!data.ShowSkins;}
    }
    void PaintSkin(Profile p,bool body,Action<BitmapSource> set){
        if(!data.ShowSkins||closedApp)return;
        if(testingMode){
            if(!skinPreview)return;
            BitmapSource img;
            string dest=p.Name+(body?"#full":"#face");
            if(previews.TryGetValue(dest,out img))set(img);
            return;
        }
        if(skins==null)skins=new SkinBank(Storage.Root){Paused=pausedByUser};
        skins.Show(p,body,set);
    }
    void SkinOptions(){
        var f=new Form(this,"Скины аккаунтов","Orbit запрашивает публичные миниатюры по никам текущей страницы у Roblox. Картинки хранятся на этом ПК в зашифрованном кэше и обновляются при открытии после 12 часов.");
        Gap(f.Body,Wrapped("Если подпись карточки отличается от ника Roblox, проверьте её. При ошибке загрузки остаются инициалы. Скин не подтверждает вход."),12);
        var refresh=Btn("Обновить скины на странице",delegate{
            if(pausedByUser||skins!=null&&skins.Cooling){f.Warn("Получение скинов временно приостановлено. Повторите позже.");return;}
            if(skins!=null)skins.Refresh();
            f.Close();notice.Text="Запрошены новые картинки. Во время загрузки видны прежние скины.";
        },"#473A78");
        refresh.IsEnabled=data.ShowSkins;
        Gap(f.Body,refresh,16);
        Gap(f.Body,Btn(data.ShowSkins?"Показывать только инициалы":"Показывать скины Roblox",delegate{
            data.ShowSkins=!data.ShowSkins;
            try{Save();}catch{data.ShowSkins=!data.ShowSkins;throw;}
            if(!data.ShowSkins&&skins!=null){skins.Dispose();skins=null;}
            f.Close();Draw();
        }),10);
        Gap(f.Body,Btn("Закрыть",f.Close),10);
        f.ShowDialog();
    }
    static string Initials(string name){
        var s=new string(name.Where(c=>Char.IsUpper(c)).Take(2).ToArray());
        return s.Length==0?name.Substring(0,1).ToUpperInvariant():s;
    }
    FrameworkElement Avatar(Profile p,int size){
        var color=tileColors[ProfileHue(p.Name.ToLowerInvariant())];
        var panel=new Grid{Width=size,Height=size,ClipToBounds=true};
        var c=((SolidColorBrush)B(color)).Color;
        var dark=Color.FromRgb((byte)(c.R*.28),(byte)(c.G*.28),(byte)(c.B*.28));
        var medium=Color.FromRgb((byte)(c.R*.49),(byte)(c.G*.49),(byte)(c.B*.49));
        var backdrop=Box(null,Line,0,size/3);
        backdrop.Background=new LinearGradientBrush(medium,dark,48);panel.Children.Add(backdrop);
        var name=T(Initials(p.Name),size*.37,"#FFFFFF",true);
        name.HorizontalAlignment=HorizontalAlignment.Center;panel.Children.Add(name);
        var skin=Box(null,"Transparent",0,size/3);panel.Children.Add(skin);
        RenderOptions.SetBitmapScalingMode(skin,BitmapScalingMode.HighQuality);
        PaintSkin(p,false,delegate(BitmapSource src){
            name.Visibility=Visibility.Hidden;skin.Background=new ImageBrush(src){Stretch=Stretch.UniformToFill};
        });
        return panel;
    }
}
