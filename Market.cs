using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Reflection;
using System.Web.Script.Serialization;

namespace ExileLedger {
    public static class Files {
        public static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        public static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ExileLedger", "Conquerors");
        public static string Read(string key) {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(key))
            using (var sr = new StreamReader(s, Encoding.UTF8)) return sr.ReadToEnd();
        }
        public static JavaScriptSerializer Json { get { return new JavaScriptSerializer { MaxJsonLength = 24000000, RecursionLimit = 64 }; } }
        public static void Save(string path, string data) {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            var tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            File.WriteAllText(tmp, data, new UTF8Encoding(false));
            if (File.Exists(path)) File.Replace(tmp, path, null);
            else File.Move(tmp, path);
        }
        public static string N(long n) { return n.ToString("N0", Inv); }
        public static string Rate(decimal n) { return n.ToString("0.####", Inv); }
        public static Dictionary<string,int> Costs = Read("gold.tsv").Split('\n').Where(x=>x.Contains("\t"))
            .Select(x=>x.Trim().Split('\t')).ToDictionary(x=>x[0], x=>Int32.Parse(x[1]), StringComparer.OrdinalIgnoreCase);
    }
    // Data transfer objects use the public Scout field names.
    public class Token {
        public string ApiId, Text, CategoryApiId;
        public int Fee { get { int n; return Files.Costs.TryGetValue(Text??"",out n) ? n : -1; } }
        public override string ToString() { return Text; }
    }
    public class Volume { public long VolumeTraded; }
    public class RawPair {
        public int CurrencyExchangeSnapshotId;
        public Token CurrencyOne,CurrencyTwo;
        public Volume CurrencyOneData,CurrencyTwoData;
    }
    public class Header { public long Epoch; }
    public class Pair {
        public Token A,B;
        public long X,Y;
    }
    public class Snapshot {
        public long Epoch;
        public int SnapshotId;
        public List<Pair> Pairs = new List<Pair>();
        public DateTime Time { get { return DateTimeOffset.FromUnixTimeSeconds(Epoch).UtcDateTime; } }
        public bool Old {get { return (DateTime.UtcNow-Time).TotalHours>3; }}
        public void Validate() {
            if (Epoch<1600000000L || Time>DateTime.UtcNow.AddMinutes(10) || Pairs==null || Pairs.Count<20 ||
                Pairs.Any(p=>p==null || p.A==null || p.B==null || p.X<=0 || p.Y<=0 || String.IsNullOrEmpty(p.A.Text)||String.IsNullOrEmpty(p.B.Text)||
                String.IsNullOrEmpty(p.A.ApiId)||String.IsNullOrEmpty(p.B.ApiId)) ||
                !Pairs.Any(p=>(p.A.ApiId=="chaos"&&p.B.ApiId=="exalted")||(p.B.ApiId=="chaos"&&p.A.ApiId=="exalted")))
                throw new InvalidDataException("Incomplete or invalid exchange snapshot.");
        }
        public static Snapshot Parse(string meta,string pairs) {
            var h=Files.Json.Deserialize<Header>(meta);
            var rows=Files.Json.Deserialize<RawPair[]>(pairs);
            var result=new Snapshot{Epoch=h.Epoch};
            var seen=new HashSet<string>();
            foreach(var r in rows) {
                if(result.SnapshotId==0)result.SnapshotId=r.CurrencyExchangeSnapshotId;
                if(result.SnapshotId!=r.CurrencyExchangeSnapshotId)throw new InvalidDataException("Mixed exchange hours.");
                var a=r.CurrencyOne; var b=r.CurrencyTwo;
                if(a==null||b==null||String.IsNullOrEmpty(a.ApiId)||String.IsNullOrEmpty(b.ApiId)||a.ApiId==b.ApiId||
                    r.CurrencyOneData==null||r.CurrencyTwoData==null)continue;
                long x=r.CurrencyOneData.VolumeTraded,y=r.CurrencyTwoData.VolumeTraded;
                if(x<=0 || y<=0)continue;
                string key=String.CompareOrdinal(a.ApiId,b.ApiId)<0?a.ApiId+"|"+b.ApiId:b.ApiId+"|"+a.ApiId;
                if(seen.Add(key))result.Pairs.Add(new Pair{A=a,B=b,X=x,Y=y});
            }
            result.Validate();
            return result;
        }
        public static Snapshot Load(string text) {
            var data=Files.Json.Deserialize<Snapshot>(text); data.Validate();return data;
        }
        public string Compact() {
            return Files.Json.Serialize(new {Epoch,SnapshotId,Pairs=Pairs.Select(p=>new{
                A=new {p.A.ApiId,p.A.Text,p.A.CategoryApiId}, B=new {p.B.ApiId,p.B.Text,p.B.CategoryApiId},p.X,p.Y})});
        }
    }
    public class Edge {
        public Token From,To;
        public long InVolume,OutVolume;
        public string Craft;
        public bool Conversion { get {return Craft!=null;} }
        public decimal Rate {get {return (decimal)OutVolume/InVolume;}}
        public long Volume {
            get {
                if(Conversion)return long.MaxValue;
                if(From.ApiId=="exalted"||From.ApiId=="chaos")return To.ApiId=="chaos"?InVolume:OutVolume;
                return InVolume;
            }
        }
        public int Fee {get {return Conversion?0:To.Fee;}}
        public Edge Reverse(){return new Edge{From=To,To=From,InVolume=OutVolume,OutVolume=InVolume};}
    }
    public class Options {
        public int Budget=21, Reserve=0, MinVolume=400, GoldLimit=0, Sort=0;
        public decimal Buffer=6m, Share=5m;
        public bool Recipes=true;
        public void Validate(){
            if(Budget<1||Budget>10000||Reserve<0||Reserve>=Budget||MinVolume<0||GoldLimit<0||Buffer<0||Buffer>40||Share<=0||Share>100)
                throw new ArgumentException("Use a budget of 1–10,000, a smaller reserve, a 0–40% cushion and a 1–100% volume limit.");
        }
    }
    public class Route {
        public Edge[] Steps;
        public int[] Qty;
        public long Gold;
        public long Thin;
        public decimal EdgeRatio;
        public int Start {get{return Qty[0];}}
        public int End {get{return Qty[Qty.Length-1];}}
        public int Gain {get{return End-Start;}}
        public decimal Roi {get{return 100m*Gain/Start;}}
        public string Name {get{return String.Join("  →  ",Steps.Select(x=>x.To).Where(t=>t.ApiId!="chaos"&&t.ApiId!="exalted").Select(t=>t.Text));}}
        public string Kind {get{return Steps.Any(x=>x.Conversion)?"Reforge / stack":Steps.Length==3?"3 orders":"4 orders";}}
        public string GainText {get{return "+"+Gain+"c";}}
        public string Size {get{return Start+"c  →  "+End+"c";}}
        public string RoiText {get{return Roi.ToString("0.#", Files.Inv)+"%";}}
        public string GoldText { get{return Files.N(Gold);} }
        public string VolText {get{return Files.N(Thin);}}
        public string Sequence {get {return String.Join("  →  ", Steps.Select((e,j)=>Qty[j]+" "+e.From.Text).Concat(new[]{End+" Chaos Orb"}));}}
    }
}
