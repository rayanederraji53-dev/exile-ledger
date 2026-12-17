using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Threading;
using System.Linq;

namespace ExileLedger {
    public class CatalogItem {
        public string Id {get;set;}
        public string Name {get;set;}
        public string Category {get;set;}
        public decimal Chaos {get;set;}
        public int Listings {get;set;}
        public bool Stash {get;set;}
        public string Price {get{return Files.Rate(Chaos)+"c";}}
        public string Market {get{return Stash?"Listing estimate":"Exchange reference";}}
    }
    public class Section {
        public string Code,Tag,Label;
        public DateTime Checked;
        public List<CatalogItem> Rows=new List<CatalogItem>();
    }
    public class Ninja {
        public class Core {public string primary;public Dictionary<string,decimal> rates;}
        public class Item {public string id,name;}
        public class Entry {public object id;public string name,detailsId,variant;public decimal? primaryValue;public int? listingCount;}
        public Core core;public List<Item> items;public List<Entry> lines;
    }
    public static class Feeds {
        public const string League="Conquerors of Wraeclast";
        public const string Scout="https://api.poe2scout.com/poe2/Leagues/Conquerors%20of%20Wraeclast/";
        const string Api="https://poe.ninja/poe2/api/economy/";
        public static readonly string[] Codes="Currency Fragments Abyss UncutGems LineageSupportGems Essences SoulCores Idols Runes Ritual Expedition Delirium Breach Verisium Forgemarks UniqueWeapons UniqueArmours UniqueAccessories UniqueFlasks UniqueCharms UniqueJewels UniqueSanctumRelics UniqueTablets PrecursorTablets".Split(' ');
        public static readonly string[] Labels="Currency|Fragments|Abyssal Bones|Uncut Gems|Lineage Gems|Essences|Soul Cores|Idols|Runes|Omens|Expedition|Liquid Emotions|Catalysts|Verisium|Forgemarks & Bloodmarks|Unique Weapons|Unique Armours|Unique Accessories|Unique Flasks|Unique Charms|Unique Jewels|Unique Relics|Unique Tablets|Precursor Tablets".Split('|');
        public static string Download(string url,CancellationToken token,ref string tag) {
            token.ThrowIfCancellationRequested();
            var req=WebRequest.CreateHttp(url);
            req.UserAgent="ExileLedger/1.0 (personal PoE2 desktop price analysis)";
            req.Accept="application/json";
            req.AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate;
            req.Timeout=20000;req.ReadWriteTimeout=20000;
            if(!String.IsNullOrEmpty(tag)) req.Headers[HttpRequestHeader.IfNoneMatch]=tag;
            using(token.Register(req.Abort)) {
                try {
                    using(var resp=(HttpWebResponse)req.GetResponse())
                    using(var stream=resp.GetResponseStream())
                    using(var sr=new StreamReader(stream,Encoding.UTF8)){
                        if(resp.ContentLength>24000000)throw new InvalidDataException("Unexpected response size.");
                        tag=resp.Headers[HttpResponseHeader.ETag];
                        var sb=new StringBuilder();
                        var buffer=new char[16384];int n;
                        while((n=sr.Read(buffer,0,buffer.Length))>0){
                            token.ThrowIfCancellationRequested();
                            if(sb.Length>24000000)throw new InvalidDataException("Unexpected response size.");
                            sb.Append(buffer,0,n);
                        }
                        return sb.ToString();
                    }
                }catch(WebException ex){
                    using(var response=ex.Response as HttpWebResponse){
                        token.ThrowIfCancellationRequested();
                        if(response!=null&&response.StatusCode==HttpStatusCode.NotModified)return null;
                        if(response!=null&&(int)response.StatusCode==429)throw new InvalidOperationException("Service rate limit. Retry later.");
                    }
                    throw;
                }
            }
        }
        static string Get(string endpoint,CancellationToken t){
            string tag=null;
            return Download(Scout+endpoint,t,ref tag);
        }
        public static Snapshot Live(Snapshot prior,CancellationToken t) {
            var head=Get("ExchangeSnapshot",t);
            long epoch=Files.Json.Deserialize<Header>(head).Epoch;
            if(prior!=null&&prior.Epoch>epoch)throw new InvalidDataException("Feed is older than the last good snapshot.");
            if(prior!=null&&prior.Epoch==epoch)return prior;
            var data=Snapshot.Parse(head,Get("SnapshotPairs",t));
            if(prior!=null&&prior.SnapshotId==data.SnapshotId&&prior.Epoch!=data.Epoch)
                throw new InvalidDataException("Exchange hour is still rolling over. Try again shortly.");
            if(Files.Json.Deserialize<Header>(Get("ExchangeSnapshot",t)).Epoch!=epoch)
                throw new InvalidDataException("The market hour changed during download. Try again shortly.");
            return data;
        }
        public static Section GetSection(int index,Section old,CancellationToken t) {
            string code=Codes[index],label=Labels[index];
            bool stash=index>=15;
            string tag=old==null?null:old.Tag;
            string response=Download(Api+(stash?"stash/current/item":"exchange/current")+"/overview?league="+Uri.EscapeDataString(League)+"&type="+code,t,ref tag);
            if(response==null&&old!=null)return new Section{Code=code,Label=label,Rows=old.Rows,Tag=tag,Checked=DateTime.UtcNow};
            var dto=Files.Json.Deserialize<Ninja>(response);
            var names=new Dictionary<string,string>();
            if(dto.items!=null)foreach(var item in dto.items)if(item.id!=null)names[item.id]=item.name;
            decimal c=1;
            if(dto.core==null||dto.lines==null||(dto.core.primary!="chaos"&&
                (dto.core.rates==null||!dto.core.rates.TryGetValue("chaos",out c)||c<=0)))throw new InvalidDataException("Missing exchange rate in "+label);
            var sec=new Section{Code=code,Label=label,Tag=tag,Checked=DateTime.UtcNow};
            foreach(var v in dto.lines){
                if(!v.primaryValue.HasValue||v.primaryValue<=0)continue;
                var id=stash?v.detailsId:Convert.ToString(v.id);
                if(String.IsNullOrEmpty(id))continue;
                var name=v.name;
                if(String.IsNullOrWhiteSpace(name)&&!names.TryGetValue(id,out name))name=id;
                if(!String.IsNullOrEmpty(v.variant))name+=" ("+v.variant+")";
                sec.Rows.Add(new CatalogItem{Id=id,Name=name,Category=label,Stash=stash,Chaos=c*v.primaryValue.Value,Listings=v.listingCount??0});
            }
            if(sec.Rows.Count==0)throw new InvalidDataException("Empty "+label);
            return sec;
        }
        public static List<Section> Catalog(List<Section> old,Action<string> progress,CancellationToken t, out int failed) {
            var result=new List<Section>();int failures=0;failed=0;
            for(int i=0;i<Codes.Length;i++){
                t.ThrowIfCancellationRequested();
                Section sec=old.Find(x=>x.Code==Codes[i]);
                bool due=sec==null||DateTime.UtcNow-sec.Checked>TimeSpan.FromMinutes(45);
                if(due){
                    if(failures<3){
                        progress("Updating "+Labels[i]+"  "+(i+1)+"/24");
                        try{ sec=GetSection(i,sec,t);failures=0; }
                        catch(OperationCanceledException){throw;}
                        catch(Exception ex){progress(ex.Message);failed++;failures=ex is InvalidOperationException?3:failures+1;}
                        if(t.WaitHandle.WaitOne(750))t.ThrowIfCancellationRequested();
                    }else failed++;
                }
                if(sec!=null)result.Add(sec);
            }
            return result;
        }
    }
}
