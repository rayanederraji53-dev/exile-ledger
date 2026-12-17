using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading;

namespace ExileLedger {
    // Each edge is a ratio of traded quantities from the SAME snapshot.
    // A route spends whole units, with no credit for hypothetical fractional leftovers.
    public sealed class Optimizer {
        public readonly Dictionary<string,Edge> Quotes=new Dictionary<string,Edge>();
        public readonly List<Route> Results=new List<Route>();
        public int Unpriced, Examined;
        public readonly Options Opt;
        const string C="chaos", E="exalted";
        readonly decimal factor;
        public Optimizer(Snapshot snapshot,Options opt) {
            opt.Validate();Opt=opt;factor=1-opt.Buffer/100;
            foreach(var p in snapshot.Pairs) {
                var q=new Edge { From=p.A,To=p.B,InVolume=p.X,OutVolume=p.Y };
                Quotes[q.From.ApiId+"|"+q.To.ApiId]=q; Quotes[q.To.ApiId+"|"+q.From.ApiId]=q.Reverse();
            }
            Unpriced=Quotes.Values.Where(q=>q.To.Fee<0).Select(q=>q.To.ApiId).Distinct().Count();
        }
        public Edge Get(string a,string b) {
            Edge e; Quotes.TryGetValue(a+"|"+b,out e); return e;
        }
        public List<Route> Run(CancellationToken token) {
            Results.Clear();Examined=0;
            var direct=Get(C,E);
            if(direct==null)return Results;
            var prefixes=new List<Edge[]> {new[]{direct}};
            foreach(var a in Quotes.Values.Where(q=>q.From.ApiId==C && q.To.ApiId!=E && q.Volume>=Opt.MinVolume && q.Fee>=0)) {
                var b=Get(a.To.ApiId,E);
                if(b!=null&&b.Volume>=Opt.MinVolume)prefixes.Add(new[]{a,b});
            }
            // Chaos → [item A] → Exalted → [item B] → Chaos.
            foreach(var a in prefixes) {
                token.ThrowIfCancellationRequested();
                foreach(var b in prefixes) {
                    if(a==b)continue;
                    Edge[] path=new Edge[a.Length+b.Length];
                    Array.Copy(a,path,a.Length);
                    for(int k=0;k<b.Length;k++)path[a.Length+k]=b[b.Length-1-k].Reverse();
                    Add(path,token);
                }
            }
            if(Opt.Recipes) {
                Recipe("chance-shard","chance",10,"Combine",token);
                Recipe("liquid-envy","liquid-disgust",3,"Reforge",token);
                Recipe("liquid-disgust","liquid-despair",3,"Reforge",token);
                Recipe("essence-of-opulence","greater-essence-of-opulence",3,"Reforge",token);
            }
            Results.Sort(Compare);
            return Results;
        }
        void Recipe(string a,string b,int n,string action,CancellationToken token) {
            foreach(bool enterEx in new[]{false,true})foreach(bool exitEx in new[]{false,true}) {
                if(enterEx&&exitEx)continue;
                Edge buy=Get(enterEx?E:C,a),sell=Get(b,exitEx?E:C);
                if(buy==null||sell==null)continue;
                var list=new List<Edge>();
                if(enterEx)list.Add(Get(C,E));
                list.Add(buy);
                list.Add(new Edge{From=buy.To,To=sell.From,InVolume=n,OutVolume=1,Craft=action});
                list.Add(sell);
                if(exitEx)list.Add(Get(E,C));
                Add(list.ToArray(),token);
            }
        }
        public int Compare(Route a,Route b) {
            int x=0;
            if(Opt.Sort==1)x=b.Roi.CompareTo(a.Roi);
            else if(Opt.Sort==2)x=(a.Gold/(decimal)a.Gain).CompareTo(b.Gold/(decimal)b.Gain);
            else if(Opt.Sort==3)x=a.Start.CompareTo(b.Start);
            if(x==0)x=b.Gain.CompareTo(a.Gain);
            if(x==0)x=a.Start.CompareTo(b.Start);
            if(x==0)x=a.Gold.CompareTo(b.Gold);
            if(x==0)x=b.Thin.CompareTo(a.Thin);
            if(x==0)x=String.CompareOrdinal(a.Name,b.Name);
            return x;
        }
        void Add(Edge[] path,CancellationToken token) {
            long thin=long.MaxValue;
            decimal ratio=1;
            int last=path.Length;
            var rates=new decimal[last];
            for(int i=0;i<last;i++){
                var e=path[i];
                if(e==null||e.Fee<0||e.Volume<Opt.MinVolume)return;
                thin=Math.Min(thin,e.Volume);
                rates[i]=e.Rate*(e.Conversion?1:factor);
                ratio*=rates[i];
            }
            Examined++;
            if(ratio<=1)return;
            Route best=null;
            var qty=new int[last+1];
            int max=Opt.Budget-Opt.Reserve;
            // Try every start size. Floor after each trade, then walk back from
            // the final amount to use only as much of each input as is needed.
            int previous=0;
            for(int spend=1;spend<=max;spend++){
                if((spend&127)==0)token.ThrowIfCancellationRequested();
                qty[0]=spend;
                bool ok=true;
                for(int i=0;i<last;i++){
                    decimal output=Decimal.Floor(qty[i]*rates[i]+0.000000000001m);
                    if(output<1||output>100000000){ok=false;break;}
                    qty[i+1]=(int)output;
                }
                if(!ok||qty[last]<=previous)continue;
                previous=qty[last];
                long gold=0;
                for(int i=last-1;i>=0;i--){
                    var q=path[i];
                    int input=(int)Decimal.Ceiling(qty[i+1]/rates[i]-0.000000000001m);
                    qty[i]=input;
                    if(!q.Conversion && (input*100m>q.InVolume*Opt.Share||qty[i+1]*100m>q.OutVolume*Opt.Share))ok=false;
                    gold+=(long)qty[i+1]*q.Fee;
                }
                // All required quantities are monotone, so larger lots also exceed these caps.
                if(!ok || (Opt.GoldLimit>0&&gold>Opt.GoldLimit))break;
                if(qty[0]>spend||qty[last]<=qty[0])continue;
                if(Opt.Sort==0&&best!=null&&qty[last]-qty[0]<=best.Gain)continue;
                var r=new Route{Steps=path,Qty=qty,Thin=thin,EdgeRatio=ratio,Gold=gold};
                if(best==null||Compare(r,best)<0){
                    r.Qty=(int[])qty.Clone(); best=r;
                    if(Opt.Sort==3)break;
                }
            }
            if(best!=null)Results.Add(best);
        }

    }
}
