using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;

partial class Orbit {
    void LoadArtSamples(){
        skinPreview=testingMode&&Headless&&!String.IsNullOrEmpty(testArtFolder)&&Environment.GetCommandLineArgs().Contains("--sample-art");
        if(!skinPreview)return;
        int n=0;
        foreach(var p in data.Profiles.Take(6)){
            foreach(bool full in new[]{true,false}){
                string file=System.IO.Path.Combine(testArtFolder,n+(full?"-f.png":"-h.png"));
                if(!File.Exists(file))continue;
                var src=SkinApi.Decode(File.ReadAllBytes(file),full);
                if(src!=null)previews[p.Name+(full?"#full":"#face")]=src;
            }
            n++;
        }
    }
    class ArtFixtures:HttpMessageHandler {
        public int Lookups,Art,Files;
        public bool Limit,SentOnlyName=true;
        public byte[] Png;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken cancel){
            var response=new HttpResponseMessage(Limit?(HttpStatusCode)429:HttpStatusCode.OK);
            SentOnlyName&=req.Headers.Authorization==null&&!req.Headers.Contains("Cookie");
            string host=req.RequestUri.Host;
            if(host=="users.roblox.com"){
                Lookups++;
                string text=await req.Content.ReadAsStringAsync().ConfigureAwait(false);
                SentOnlyName&=text.Contains("Demo_Skin")&&!text.Contains("offline-private")&&!text.Contains("PLACEHOLDER");
                response.Content=new StringContent("{\"data\":[{\"id\":72001,\"name\":\"Demo_Skin\",\"requestedUsername\":\"Demo_Skin\"}]}");
            }else if(host=="thumbnails.roblox.com"){
                Art++;
                response.Content=new StringContent("{\"data\":[{\"targetId\":72001,\"state\":\"Completed\",\"imageUrl\":\"https://tr.rbxcdn.com/image.png\"},{\"targetId\":1,\"state\":\"Completed\",\"imageUrl\":\"https://example.org/file\"}]}");
            }else if(host=="tr.rbxcdn.com"){Files++;response.Content=new ByteArrayContent(Png);}
            else throw new InvalidOperationException("Unexpected non-fixture request");
            return response;
        }
    }
    async Task TestPublicSkins(){
        Check(SkinApi.PublicImage("https://tr.rbxcdn.com/test.png")&&!SkinApi.PublicImage("file:///tmp/no.png")&&
            !SkinApi.PublicImage("https://tr.rbxcdn.com.evil.example/f")&&!SkinApi.PublicImage("https://tr.rbxcdn.com:123/f")&&
            !SkinApi.PublicImage("https://test@tr.rbxcdn.com/file")&&!SkinApi.PublicImage("http://tr.rbxcdn.com/file"),"Avatar CDN origin validation");
        Check(SkinApi.Decode(new byte[64],true)==null&&SkinApi.Decode(new byte[540000],false)==null,"Reject malformed and oversized avatar images");
        var sample=new Profile{Name="Demo_Skin",Group="offline-private",Note="offline-private"};
        var requests=new List<SkinApi.Item>{new SkinApi.Item(sample,true),new SkinApi.Item(sample,false)};
        var fake=new ArtFixtures();
        using(var buffer=new MemoryStream()){
            var encoder=new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(32,32,96,96,PixelFormats.Bgra32,null,new byte[4096],128)));
            encoder.Save(buffer);fake.Png=buffer.ToArray();
        }
        using(var api=new SkinApi(Storage.Root,fake)){
            var fresh=await Task.Run(()=>api.Remote(requests));
            Check(fresh.Count==2&&fresh.Values.All(v=>v.IsFrozen)&&fake.Lookups==1&&fake.Art==2&&fake.Files==2&&fake.SentOnlyName,"Single public name lookup and two avatar sizes without secrets");
            Check(requests.All(r=>api.Local(r)!=null&&!api.Local(r).Stale),"Full body and headshot cached separately");
            var changed=sample.Copy();changed.Name="Demo_Renamed";
            Check(api.Local(new SkinApi.Item(changed,true))==null,"Renaming a card cannot reuse previous name's skin");
            api.Remove(sample);
            Check(requests.All(r=>api.Local(r)==null),"Profile avatar cache removal");
        }
        var limit=new ArtFixtures{Limit=true};
        using(var api=new SkinApi(Storage.Root,limit)){
            await api.Remote(requests);await api.Remote(requests);
            Check(api.Cooling&&limit.Lookups==1&&limit.Art+limit.Files==0,"Avatar limit stops further requests");
        }
    }
}
