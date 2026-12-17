using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Net;
namespace ExileLedger {
    class Check {
        static int count;
        static void Assert(bool ok,string label) {
            if(!ok)throw new Exception("Failed: "+label);
            count++;
        }
        static void Test(Snapshot data){
            var opt=new Options();
            var calc=new Optimizer(data,opt);
            var results=calc.Run(CancellationToken.None);
            Console.WriteLine("{0:u}  {1} pairs, {2} missing fees, {3} candidates, {4} profitable",data.Time,data.Pairs.Count,calc.Unpriced,calc.Examined,results.Count);
            foreach(var r in results.Take(4))Console.WriteLine(r.Sequence+" = "+r.Gain+"c, "+r.Gold+" gold");
            var ex=calc.Get("chaos","exalted");
            Assert(ex!=null&&ex.Rate>0&&Math.Abs(ex.Rate*ex.Reverse().Rate-1m)<0.000001m,"rate direction");
            foreach(int budget in new[]{1,6,11,15,21,100,500}){
                foreach(int sort in new[]{0,1,2,3}){
                    opt=new Options{Budget=budget,Reserve=budget/5,Sort=sort,GoldLimit=sort==2?25000:0};
                    calc=new Optimizer(data,opt);results=calc.Run(CancellationToken.None);
                    for(int i=0;i<results.Count;i++){
                        Route r=results[i];long cost=0;
                        Assert(i==0||calc.Compare(results[i-1],r)<=0,"ordering");
                        Assert(r.Gain>0&&r.Start>0&&r.Start<=budget-opt.Reserve,"budget");
                        Assert(r.Steps.First().From.ApiId=="chaos"&&r.Steps.Last().To.ApiId=="chaos","cycle");
                        for(int j=0;j<r.Steps.Length;j++){
                            Edge e=r.Steps[j];
                            Assert(j==0||r.Steps[j-1].To.ApiId==e.From.ApiId,"continuity");
                            Assert(r.Qty[j+1]>0&&r.Qty[j+1]<=r.Qty[j]*e.Rate*(e.Conversion?1:1-opt.Buffer/100)+0.000001m,"whole units");
                            if(e.Conversion)Assert(r.Qty[j]==r.Qty[j+1]*e.InVolume,"ingredient count");
                            else Assert(e.Volume>=opt.MinVolume&&r.Qty[j]*100m<=e.InVolume*opt.Share&&r.Qty[j+1]*100m<=e.OutVolume*opt.Share,"liquidity");
                            cost+=r.Qty[j+1]*e.Fee;
                        }
                        Assert(r.Gold==cost&&(opt.GoldLimit==0||cost<=opt.GoldLimit),"gold");
                    }
                }
            }
            Assert(!new Optimizer(data,new Options{GoldLimit=1}).Run(CancellationToken.None).Any(),"low gold");
            Assert(!new Optimizer(data,new Options{MinVolume=Int32.MaxValue}).Run(CancellationToken.None).Any(),"thin market");
            bool rejected=false;
            try{new Optimizer(data,new Options{Reserve=21});}catch(ArgumentException){rejected=true;}
            Assert(rejected,"reserve");
            Console.WriteLine("Checks passed: "+count);
        }
        public static int Main(string[] args){
            ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
            try{
                if(args.Contains("live")){
                    var snapshot=Feeds.Live(null,CancellationToken.None);
                    Files.Save("build/live.json",snapshot.Compact());
                    Console.WriteLine("Fetched "+snapshot.Pairs.Count+" pairs");
                    int failed;
                    var catalog=Feeds.Catalog(new List<Section>(),Console.WriteLine,CancellationToken.None,out failed);
                    Files.Save("build/catalog.json",Files.Json.Serialize(catalog));
                    Console.WriteLine("Sections "+catalog.Count+", failed "+failed+", items "+catalog.Sum(x=>x.Rows.Count));
                    if(failed!=0)return 2;
                } else if(args.Contains("fixture")){
                    var data=Snapshot.Parse(File.ReadAllText("testdata/meta.json"),File.ReadAllText("testdata/pairs.json"));
                    Files.Save("build/fixture.json",data.Compact());
                    Assert(data.Pairs.First(p=>p.A.ApiId=="chaos"&&p.B.ApiId=="exalted").Y==710960,"fixture volume");
                    Test(Snapshot.Load(data.Compact()));
                } else {
                    Test(Snapshot.Load(File.ReadAllText("sample.json")));
                }
                return 0;
            }catch(Exception e){Console.Error.WriteLine(e);return 1;}
        }
    }
}
