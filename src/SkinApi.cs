using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Media.Imaging;

// Public Roblox profile artwork only. This client never shares the website session.
sealed class SkinApi : IDisposable {
    public sealed class Item {
        public readonly string Name,Key,Id;
        public readonly bool Body;
        public Item(Profile profile,bool body){
            Name=profile.Name;Key=Guid.ParseExact(profile.Key,"N").ToString("N");Body=body;
            Id=Key+"/"+Name.ToLowerInvariant()+(body?"/full":"/face");
        }
    }
    public sealed class Result {
        public BitmapSource Image;
        public bool Stale;
    }
    public sealed class Payload<T> { public T[] data { get; set; } }
    public sealed class PublicName {
        public string requestedUsername { get; set; }
        public string name { get; set; }
        public long id { get; set; }
    }
    public sealed class Thumb {
        public long targetId {get;set;}
        public string state {get;set;}
        public string imageUrl {get;set;}
    }
    const int Max=524288;
    readonly string folder;
    readonly HttpClient client;
    readonly CancellationTokenSource stop=new CancellationTokenSource();
    readonly Dictionary<string,long> known=new Dictionary<string,long>(StringComparer.OrdinalIgnoreCase);
    long cooldown;
    public bool Cooling { get{return DateTime.UtcNow.Ticks<Interlocked.Read(ref cooldown);} }
    public SkinApi(string root,HttpMessageHandler transport=null){
        // The legacy Framework host does not negotiate a modern TLS version by default.
        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        folder=Path.Combine(root,"Avatars");
        client=new HttpClient(transport??new HttpClientHandler{UseCookies=false,UseDefaultCredentials=false,AllowAutoRedirect=false,
            AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate});
        client.Timeout=TimeSpan.FromSeconds(7);client.MaxResponseContentBufferSize=Max;
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Orbit/1.7");
    }
    public void Dispose(){stop.Cancel();client.Dispose();}
    static bool Plain(string path){
        return (File.GetAttributes(path)&FileAttributes.ReparsePoint)==0;
    }
    string FileFor(Item req){return Path.Combine(folder,req.Key+(req.Body?"-full.bin":"-face.bin"));}
    public void Remove(Profile p){
        foreach(var body in new[]{true,false})try{
            var path=FileFor(new Item(p,body));
            if(Directory.Exists(folder)&&Plain(folder)&&File.Exists(path)&&Plain(path))File.Delete(path);
        }catch{}
    }
    static byte[] Entropy(Item req){return Encoding.UTF8.GetBytes("Orbit/skins/v1/"+req.Id);}
    public static bool PublicImage(string url){
        Uri u;
        return Uri.TryCreate(url,UriKind.Absolute,out u)&&u.Scheme=="https"&&u.IsDefaultPort&&u.UserInfo==""&&
            u.Host.EndsWith(".rbxcdn.com",StringComparison.OrdinalIgnoreCase)&&u.AbsolutePath.Length>1;
    }
    public static BitmapSource Decode(byte[] png,bool full){
        if(png==null||png.Length<32||png.Length>Max||png[0]!=137||png[1]!=80||png[2]!=78||png[3]!=71||
           png[4]!=13||png[5]!=10||png[6]!=26||png[7]!=10||png[12]!=73||png[13]!=72||png[14]!=68||png[15]!=82)return null;
        int w=IPAddress.NetworkToHostOrder(BitConverter.ToInt32(png,16));
        int h=IPAddress.NetworkToHostOrder(BitConverter.ToInt32(png,20));
        if(w!=h||w<32||w>512)return null;
        try{
            using(var src=new MemoryStream(png,false)){
                var bmp=new BitmapImage();
                bmp.BeginInit();bmp.CacheOption=BitmapCacheOption.OnLoad;
                bmp.CreateOptions=BitmapCreateOptions.IgnoreColorProfile;
                bmp.DecodePixelWidth=Math.Min(w,full?180:100);bmp.StreamSource=src;bmp.EndInit();
                bmp.Freeze();return bmp;
            }
        }catch{return null;}
    }
    public Result Local(Item req){
        try{
            var path=FileFor(req);var info=new FileInfo(path);
            if(!info.Exists||info.Length>Max+4096||!Plain(folder)||!Plain(path))return null;
            var bytes=ProtectedData.Unprotect(File.ReadAllBytes(path),Entropy(req),DataProtectionScope.CurrentUser);
            var img=Decode(bytes,req.Body);
            return img==null?null:new Result{Image=img,Stale=info.LastWriteTimeUtc<DateTime.UtcNow.AddHours(-12)};
        }catch{return null;}
    }
    public void Cache(Item req,byte[] bytes){
        string temp=null;
        try{
            if(stop.IsCancellationRequested)return;
            Directory.CreateDirectory(folder);if(!Plain(folder))return;
            string dest=FileFor(req);
            if(File.Exists(dest)&&!Plain(dest))return;
            temp=dest+"."+Guid.NewGuid().ToString("N")+".tmp";
            File.WriteAllBytes(temp,ProtectedData.Protect(bytes,Entropy(req),DataProtectionScope.CurrentUser));
            if(File.Exists(dest))File.Replace(temp,dest,null);else File.Move(temp,dest);
            temp=null;
        }catch{}finally{if(temp!=null)try{File.Delete(temp);}catch{}}
    }
    async Task<byte[]> Send(HttpRequestMessage req){
        using(req)try{
            if(stop.IsCancellationRequested||Cooling)return null;
            using(var response=await client.SendAsync(req,stop.Token).ConfigureAwait(false)){
                if((int)response.StatusCode==429){
                    var retry=response.Headers.RetryAfter;
                    var until=DateTime.UtcNow.AddMinutes(15);
                    if(retry!=null){
                        if(retry.Delta.HasValue&&retry.Delta.Value.TotalMinutes>15)until=DateTime.UtcNow.Add(retry.Delta.Value);
                        if(retry.Date.HasValue&&retry.Date.Value.UtcDateTime>until)until=retry.Date.Value.UtcDateTime;
                    }
                    Interlocked.Exchange(ref cooldown,until.Ticks);return null;
                }
                if(!response.IsSuccessStatusCode||response.Content.Headers.ContentLength>Max)return null;
                return await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
            }
        }catch{return null;}
    }
    async Task<T[]> Json<T>(HttpRequestMessage request){
        try{
            var bytes=await Send(request).ConfigureAwait(false);
            if(bytes!=null){
                var obj=new JavaScriptSerializer{MaxJsonLength=Max,RecursionLimit=10}.Deserialize<Payload<T>>(Encoding.UTF8.GetString(bytes));
                if(obj!=null&&obj.data!=null)return obj.data;
            }
        }catch{}
        return new T[0];
    }
    async Task Resolve(IEnumerable<string> names){
        var needed=names.Where(n=>Storage.Valid(n)&&!known.ContainsKey(n)).Distinct(StringComparer.OrdinalIgnoreCase).Take(50).ToArray();
        if(needed.Length==0)return;
        var body=new JavaScriptSerializer().Serialize(new{usernames=needed,excludeBannedUsers=false});
        var request=new HttpRequestMessage(HttpMethod.Post,"https://users.roblox.com/v1/usernames/users");
        request.Content=new StringContent(body,Encoding.UTF8,"application/json");
        var result=await Json<PublicName>(request).ConfigureAwait(false);
        foreach(var r in result.Where(r=>r!=null&&r.id>0)){
            string requested=r.requestedUsername??r.name;
            if(needed.Contains(requested,StringComparer.OrdinalIgnoreCase)&&String.Equals(r.name,requested,StringComparison.OrdinalIgnoreCase))
                known[requested]=r.id;
        }
    }
    public async Task<Dictionary<string,BitmapSource>> Remote(IList<Item> items){
        var output=new Dictionary<string,BitmapSource>();
        if(Cooling||stop.IsCancellationRequested||items.Count==0)return output;
        await Resolve(items.Select(x=>x.Name)).ConfigureAwait(false);
        foreach(bool body in new[]{true,false}){
            var reqs=items.Where(x=>x.Body==body&&known.ContainsKey(x.Name)).Take(50).ToList();
            var ids=reqs.Select(x=>known[x.Name]).Distinct().ToList();
            if(ids.Count==0||Cooling||stop.IsCancellationRequested)continue;
            string url="https://thumbnails.roblox.com/v1/users/"+(body?"avatar":"avatar-headshot")+
                 "?userIds="+String.Join(",",ids)+"&size="+(body?"180x180":"100x100")+"&format=Png&isCircular=false";
            var response=await Json<Thumb>(new HttpRequestMessage(HttpMethod.Get,url)).ConfigureAwait(false);
            var allowed=response.Where(x=>x!=null&&ids.Contains(x.targetId)&&x.state=="Completed"&&PublicImage(x.imageUrl))
                .GroupBy(x=>x.targetId).ToDictionary(g=>g.Key,g=>g.First().imageUrl);
            var groups=reqs.Where(r=>allowed.ContainsKey(known[r.Name])).GroupBy(r=>allowed[known[r.Name]]).ToList();
            for(int i=0;i<groups.Count&&!Cooling&&!stop.IsCancellationRequested;i+=3){
                var wave=groups.Skip(i).Take(3).ToArray();
                var images=await Task.WhenAll(wave.Select(group=>Send(new HttpRequestMessage(HttpMethod.Get,group.Key)))).ConfigureAwait(false);
                for(int j=0;j<wave.Length;j++){
                    var img=Decode(images[j],body);
                    if(img==null)continue;
                    foreach(var req in wave[j]){output[req.Id]=img;Cache(req,images[j]);}
                }
            }
        }
        return output;
    }
}
