using System;
using System.Linq;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Globalization;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Markup;
using System.Windows.Threading;
using Microsoft.Win32;

[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]

namespace ExileLedger {
    class PriceRow {
        public string Name{get;set;} public string Detail{get;set;} public string Fee{get;set;}
        public string Chaos{get;set;} public string Exalted{get;set;} public string Reference{get;set;}
        public string Note{get;set;}
    }
    class Program {
        [STAThread] public static int Main(){
            try {
                ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
                var app=new Application();
                app.DispatcherUnhandledException+=(s,e)=>{MessageBox.Show(e.Exception.Message,"Exile Ledger");e.Handled=true;};
                var ui=new Desktop(false);
                app.Run(ui.W);
                return 0;
            }catch(Exception ex){MessageBox.Show(ex.GetBaseException().Message,"Exile Ledger • Startup");return 1;}
        }
    }

    class Desktop {
        internal Window W;
        internal T Find<T>(string n) where T:FrameworkElement {return (T)W.FindName(n);}
        TextBlock L(string n){return Find<TextBlock>(n);}
        TextBox Box(string n){return Find<TextBox>(n);}
        ListBox List(string n){return Find<ListBox>(n);}
        Button Btn(string n){return Find<Button>(n);}
        static SolidColorBrush ColorOf(string s){return (SolidColorBrush)new BrushConverter().ConvertFrom(s);}
        static readonly Brush Mint=ColorOf("#61E4BA"),Dim=ColorOf("#A2B3C8"),Amber=ColorOf("#F3C477"),Red=ColorOf("#FF958B"),White=ColorOf("#EEF3FA");
        readonly string[] optNames={"Budget","Reserve","Gold","Buffer","Volume","Share"};
        readonly string[] kinds={"All routes","3 orders","4 orders","Reforge / stack"};
        readonly string[] sorts={"Profit","ROI","Gold efficiency","Low spend"};
        int mode,sort;
        readonly string Cache=Path.Combine(Files.Root,"market.json"),Reference=Path.Combine(Files.Root,"catalog.json"),Preferences=Path.Combine(Files.Root,"options.json");
        Snapshot data;
        List<Section> catalog;
        Options options;
        List<Route> trades=new List<Route>(),view=new List<Route>();
        readonly List<TextBox> fields=new List<TextBox>();
        readonly List<TextBlock> captions=new List<TextBlock>();
        Route selected;
        int[] verified;
        bool loading,refreshing,example,fromCache,partial,liveFailed,closing,valid,compact;
        readonly bool preview;
        readonly CancellationTokenSource lifetime=new CancellationTokenSource();
        CancellationTokenSource searchCancel;
        readonly DispatcherTimer debounce=new DispatcherTimer(),hourly=new DispatcherTimer();
        DateTime lastManualCheck,lastChecked;
        bool started,sameHour;
        internal Func<Snapshot,CancellationToken,Snapshot> ReadExchange=Feeds.Live;
        internal delegate List<Section> CatalogReader(List<Section> old,Action<string> progress,CancellationToken token,out int failed);
        internal CatalogReader ReadCatalog=Feeds.Catalog;
        public Desktop(bool test) {
            preview=test;
            W=(Window)XamlReader.Parse(Files.Read("Main.xaml"));
            WindowFit.Attach(W);
            Find<Grid>("Viewport").SizeChanged+=(s,e)=>Layout(e.NewSize);
            data=Snapshot.Load(Files.Read("sample"));
            example=true;
            catalog=Files.Json.Deserialize<List<Section>>(Files.Read("reference"));
            var start=new Options();
            if(!test){
                try{var d=Snapshot.Load(File.ReadAllText(Cache));if(d.Epoch>=data.Epoch){data=d;example=false;fromCache=true;}}catch(Exception){}
                try{var refs=Files.Json.Deserialize<List<Section>>(File.ReadAllText(Reference));if(refs.Count>0&&refs.All(r=>r!=null&&r.Rows!=null&&r.Rows.All(i=>i!=null&&i.Name!=null)))catalog=refs;}catch(Exception){}
                try{var x=Files.Json.Deserialize<Options>(File.ReadAllText(Preferences));x.Validate();if(x.Sort>=0&&x.Sort<4)start=x;}catch(Exception){}
            }
            SetOptions(start);
            debounce.Interval=TimeSpan.FromMilliseconds(280);
            debounce.Tick+=(s,e)=>{debounce.Stop();Recompute();};
            hourly.Interval=TimeSpan.FromHours(1);
            hourly.Tick+=(s,e)=>Refresh();
            foreach(var n in optNames)Box(n).TextChanged+=(s,e)=>{if(!loading){debounce.Stop();debounce.Start();}};
            Btn("Reload").Click+=(s,e)=>Refresh(true);
            Btn("Reset").Click+=(s,e)=>{SetOptions(new Options());mode=0;Box("Search").Clear();Recompute();};
            Btn("Flips").Click+=(s,e)=>Navigate(false);
            Btn("Index").Click+=(s,e)=>Navigate(true);
            Btn("Sort").Click+=(s,e)=>{sort=(sort+1)%sorts.Length;Recompute();};
            Btn("Type").Click+=(s,e)=>{mode=(mode+1)%kinds.Length;Filter();};
            Btn("Export").Click+=(s,e)=>Export();
            Btn("Restore").Click+=(s,e)=>Detail(selected);
            Btn("Copy").Click+=(s,e)=>Copy();
            Btn("Help").Click+=(s,e)=>Explain();
            Box("Search").TextChanged+=(s,e)=>Filter();
            Box("Lookup").TextChanged+=(s,e)=>Prices();
            List("Trades").SelectionChanged+=(s,e)=>Detail(List("Trades").SelectedItem as Route);
            List("Categories").ItemsSource=new[]{"All categories"}.Concat(Feeds.Labels).ToArray();
            List("Categories").SelectionChanged+=(s,e)=>Prices();
            List("Categories").SelectedIndex=0;
            Navigate(false);UpdateStamp();
            W.Closing+=(s,e)=>{closing=true;lifetime.Cancel();if(searchCancel!=null)searchCancel.Cancel();debounce.Stop();hourly.Stop();};
            if(!test)W.ContentRendered+=(s,e)=>{if(started)return;started=true;Recompute();Refresh();hourly.Start();};
        }
        Thickness StepMargin { get {return compact?new Thickness(0,3,5,3):new Thickness(0,6,5,6);} }
        void Layout(Size size) {
            if(size.Width<1||size.Height<1)return;
            // Let the grids fill the client area. Scale only below the space needed
            // for the two tables and the fixed controls around the scrolling lists.
            var stage=Find<Grid>("Stage");
            double scale=Math.Min(1,Math.Min(size.Width/900,size.Height/525));
            stage.LayoutTransform=scale==1?Transform.Identity:new ScaleTransform(scale,scale);
            bool small=size.Width<1110||size.Height<725;
            if(small==compact)return;
            compact=small;
            stage.Margin=small?new Thickness(12,7,12,6):new Thickness(24,16,24,12);
            stage.RowDefinitions[0].Height=new GridLength(small?52:58);
            Find<Grid>("Header").Margin=new Thickness(0,0,0,small?6:12);
            var bar=Find<Border>("Bar");
            bar.Padding=small?new Thickness(10,7,10,7):new Thickness(15,12,15,12);
            bar.Margin=new Thickness(0,0,0,small?8:14);
            Find<Border>("OrderPanel").Padding=small?new Thickness(10):new Thickness(16,14,16,14);
            Find<DockPanel>("OrderHeader").Margin=new Thickness(0,0,0,small?6:12);
            Find<Border>("Summary").Padding=small?new Thickness(9,6,9,6):new Thickness(12,10,12,10);
            foreach(var row in Find<StackPanel>("Steps").Children.OfType<DockPanel>())row.Margin=StepMargin;
        }
        void SetOptions(Options opt) {
            loading=true;
            var vals=new[]{opt.Budget,opt.Reserve,opt.GoldLimit,opt.Buffer,opt.MinVolume,opt.Share};
            for(int i=0;i<optNames.Length;i++)Box(optNames[i]).Text=vals[i].ToString(Files.Inv);
            sort=opt.Sort;loading=false;
        }
        int IntVal(string n) {
            int v;
            if(!int.TryParse(Box(n).Text.Trim(),NumberStyles.None,Files.Inv,out v))throw new ArgumentException("Enter whole nonnegative quantities.");
            return v;
        }
        decimal Percent(string n){
            decimal v;
            if(!decimal.TryParse(Box(n).Text.Trim().Replace(',','.'),NumberStyles.AllowDecimalPoint,Files.Inv,out v))throw new ArgumentException("Check percentage settings.");
            return v;
        }
        void Status(string msg,bool alert=false){
            L("Status").Text=msg;L("Status").ToolTip=msg;L("Status").Foreground=alert?Amber:Dim;
        }
        void UpdateStamp(){
            string label=example?"Example":fromCache?"Cached":liveFailed?"Offline":"Exchange";
            L("Hour").Text=label+"  ·  "+data.Time.ToString("dd MMM  HH:mm 'UTC'",Files.Inv);
            bool warn=example||data.Old||fromCache||liveFailed;
            L("Hour").Foreground=warn?Amber:Mint;
            L("Age").Text=(data.Old?"Stale data  ·  ":"")+Files.N(data.Pairs.Count)+" pairs  ·  "+catalog.Count+"/24 categories";
        }
        void Navigate(bool index){
            Btn("Flips").Background=ColorOf(index?"#17202F":"#27414A");
            Btn("Index").Background=ColorOf(index?"#27414A":"#17202F");
            Btn("Flips").Foreground=index?Dim:Mint;Btn("Index").Foreground=index?Mint:Dim;
            Find<Grid>("Trading").Visibility=index?Visibility.Collapsed:Visibility.Visible;
            Find<Grid>("Prices").Visibility=index?Visibility.Visible:Visibility.Collapsed;
            Find<Border>("Bar").Visibility=index?Visibility.Collapsed:Visibility.Visible;
            if(index)Prices();
        }
        void DescribeState(){
            if(refreshing)return;
            bool warn=example||data.Old||fromCache||partial||liveFailed;
            string state=(example?"Bundled example. ":fromCache?"Saved snapshot. ":data.Old?"Older snapshot. ":"")+
                (partial?"Some category prices are cached. ":"");
            string checkedAt=lastChecked==default(DateTime)?"":"Checked "+lastChecked.ToString("HH:mm:ss 'UTC'",Files.Inv)+
                (sameHour?" · Same market hour. ":" · Exchange updated. ");
            Status(checkedAt+state+"Hourly trade averages. Verify prices and stock in game.",warn);
        }


        internal async void Refresh(bool manual=false){
            if(refreshing||closing)return;
            var requested=DateTime.UtcNow;
            var next=lastManualCheck.AddMinutes(5);
            if(manual&&requested<next){
                string message=liveFailed?"Last exchange check failed. ":"";
                Status(message+"Manual refresh available at "+next.ToString("HH:mm:ss 'UTC'",Files.Inv)+
                    ". Automatic checks run hourly.",liveFailed);return;
            }
            if(manual)lastManualCheck=requested;
            refreshing=true;
            var button=Btn("Reload");
            button.Content="Updating";button.IsEnabled=false;
            var token=lifetime.Token;
            string fail=null;
            try{
                try{
                    Status("Checking the latest PoE2Scout exchange snapshot…");
                    var prior=example?null:data;
                    var now=await Task.Run(()=>ReadExchange(prior,token),token);
                    if(closing)return;
                    if(now.Epoch<data.Epoch)throw new InvalidDataException("Service returned an earlier hour.");
                    sameHour=Object.ReferenceEquals(now,prior);
                    data=now;fromCache=false;example=false;liveFailed=false;
                    lastChecked=DateTime.UtcNow;
                    UpdateStamp();
                    if(!sameHour){
                        Recompute();Prices();
                        if(!preview)try{Files.Save(Cache,now.Compact());}catch(IOException){}catch(UnauthorizedAccessException){}
                    }
                }catch(OperationCanceledException){return;}
                catch(Exception ex){fail=ex.GetBaseException().Message;liveFailed=true;UpdateStamp();}
                var old=catalog;
                int failed=0;
                var progress=new Progress<string>(p=>{if(!closing&&refreshing)Status((fail==null?"":"Exchange unavailable. ")+p);});
                var list=await Task.Run(()=>ReadCatalog(old,((IProgress<string>)progress).Report,token,out failed),token);
                if(closing)return;
                catalog=list;partial=failed>0||list.Count!=24;
                Prices();
                if(!preview)Files.Save(Reference,Files.Json.Serialize(list));
            }catch(OperationCanceledException){return;}
            catch(Exception ex){partial=true;fail=fail??ex.GetBaseException().Message;}
            finally{refreshing=false;button.Content="Refresh";button.IsEnabled=true;UpdateStamp();}
            if(fail!=null)Status("Refresh incomplete. "+fail+"  •  See the snapshot date above.",true);
            else DescribeState();
        }
        internal async void Recompute(){
            debounce.Stop();
            if(searchCancel!=null)searchCancel.Cancel();
            var cancel=new CancellationTokenSource();
            searchCancel=cancel;
            Btn("Sort").Content="Sort · "+sorts[sort];
            try{
                var opt=new Options{Budget=IntVal("Budget"),Reserve=IntVal("Reserve"),MinVolume=IntVal("Volume"),GoldLimit=IntVal("Gold"),
                    Share=Percent("Share"),Buffer=Percent("Buffer"),Sort=sort};
                opt.Validate();
                var engine=new Optimizer(data,opt);
                L("Count").Text="Checking whole quantities…";
                if(!preview){try{Files.Save(Preferences,Files.Json.Serialize(opt));}catch(Exception){}}
                List<Route> found;
                if(preview)found=engine.Run(cancel.Token);
                else found=await Task.Run(()=>engine.Run(cancel.Token),cancel.Token);
                if(cancel.IsCancellationRequested||closing)return;
                options=opt;trades=found;valid=true;
                L("Count").ToolTip=Files.N(engine.Examined)+" paths met volume and fee checks. "+engine.Unpriced+" items without a known fee excluded.";
                Filter();
                if(!refreshing&&!liveFailed)DescribeState();
            }catch(OperationCanceledException){}
            catch(Exception ex){
                if(cancel.IsCancellationRequested)return;
                valid=false;trades.Clear();Filter();L("Empty").Text=ex.Message;
                Status(ex.Message,true);
            }
        }
        static bool Matches(string value,string terms){
            return terms.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries).All(t=>value.IndexOf(t,StringComparison.OrdinalIgnoreCase)>=0);
        }
        void Filter(){
            string search=Box("Search").Text.Trim();
            L("Hint").Visibility=search.Length==0?Visibility.Visible:Visibility.Collapsed;
            Btn("Type").Content=kinds[mode];
            view=trades.Where(r=>(mode==0||r.Kind==kinds[mode])&&(search.Length==0||Matches(r.Sequence,search))).ToList();
            L("Count").Text=Files.N(view.Count)+" routes"+(valid?"  ·  "+(options.Budget-options.Reserve)+"c available":"");
            var list=List("Trades");
            list.ItemsSource=view;
            Btn("Export").IsEnabled=view.Count>0;
            L("Empty").Text=view.Count==0?"No profitable routes match these limits. Check the search, budget, order type and gold cap.":"";
            if(view.Count>0){list.SelectedIndex=0;list.ScrollIntoView(view[0]);}
            else Detail(null);
        }
        void Prices(){
            var categories=List("Categories");
            int ix=categories.SelectedIndex;
            if(ix<0)return;
            var query=Box("Lookup").Text.Trim();
            L("IndexHint").Visibility=query.Length>0?Visibility.Collapsed:Visibility.Visible;
            var calc=new Optimizer(data,new Options());
            List<PriceRow> rows=new List<PriceRow>();
            foreach(var s in catalog.Where(c=>ix==0||c.Label==Feeds.Labels[ix-1])){
                foreach(var r in s.Rows){
                    if(query!=""&&!Matches(r.Name+" "+r.Category,query))continue;
                    Edge c=r.Stash?null:calc.Get(r.Id,"chaos"),e=r.Stash?null:calc.Get(r.Id,"exalted");
                    int fee;
                    string gold=!r.Stash&&Files.Costs.TryGetValue(r.Name,out fee)?Files.N(fee):"—";
                    string note=r.Stash?"Asking price reference only.":("Gold is per unit received. "+(c==null?"":Files.N(c.InVolume)+" units against Chaos. ")+(e==null?"":Files.N(e.InVolume)+" units against Exalted."));
                    rows.Add(new PriceRow{Name=r.Name,Detail=r.Category+(r.Stash?"  ·  "+Files.N(r.Listings)+" listings":""),
                        Fee=gold,Reference=r.Price,Chaos=c==null?(r.Id=="chaos"?"1":"—"):Files.Rate(c.Rate),Exalted=e==null?(r.Id=="exalted"?"1":"—"):Files.Rate(e.Rate),
                        Note=r.Name+"\n"+note+"\nReference checked "+s.Checked.ToUniversalTime().ToString("dd MMM HH:mm 'UTC'",Files.Inv)});
                }
            }
            L("IndexInfo").Text=Files.N(rows.Count)+" entries. Prices in Chaos or Exalted per item. Dashes mark missing pairs or fees. Listings are excluded from flips.";
            List("AllItems").ItemsSource=rows;
        }
        void Detail(Route route){
            selected=route;
            var box=Find<StackPanel>("Steps");box.Children.Clear();
            fields.Clear();captions.Clear();verified=null;Btn("Copy").IsEnabled=false;Btn("Restore").IsEnabled=route!=null;
            Find<ScrollViewer>("Scroll").ScrollToHome();
            L("Net").Text=L("Balance").Text=L("Cost").Text="—";
            L("Check").Text="";
            if(route==null)return;
            for(int i=0;i<route.Qty.Length;i++){
                var item=i==0?route.Steps[0].From:route.Steps[i-1].To;
                var edge=i==0?null:route.Steps[i-1];
                var q=new TextBox{Text=route.Qty[i].ToString(),Width=82,MaxLength=9,FontSize=16,FontWeight=FontWeights.SemiBold,
                    VerticalAlignment=VerticalAlignment.Center,ToolTip=i==0?"Chaos to spend":"Total amount received in this step",IsReadOnly=edge!=null&&edge.Conversion};
                fields.Add(q);
                var row=new DockPanel{Margin=StepMargin};
                DockPanel.SetDock(q,Dock.Right);row.Children.Add(q);
                var words=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,5,0)};
                string step=i==0?"START":edge.Conversion?edge.Craft.ToUpperInvariant():("0"+i+"   GET");
                string rate="";
                if(edge!=null){
                    if(edge.Conversion)rate=edge.InVolume+" to 1";
                    else rate=Files.Rate(edge.Rate)+" per "+edge.From.Text;
                }
                var caption=new TextBlock{Text="START  ·  TOTAL SPEND",TextWrapping=TextWrapping.Wrap,FontSize=11,Foreground=i==0?Amber:Dim,
                    ToolTip=i==0?"Chaos spent on the first order":(edge.Conversion?rate:"Hourly average of "+rate+" · "+Files.N(edge.Volume)+" units traded")};
                captions.Add(caption);words.Children.Add(caption);
                words.Children.Add(new TextBlock{Text=item.Text,FontWeight=FontWeights.SemiBold,FontSize=15,Foreground=White,TextWrapping=TextWrapping.Wrap});
                row.Children.Add(words);
                box.Children.Add(row);
                if(i<route.Steps.Length)box.Children.Add(new Border{Height=1,Background=ColorOf("#263548")});
                q.TextChanged+=(s,e)=>CheckAmounts();
            }
            CheckAmounts();
        }


        bool editing;
        internal void CheckAmounts(){
            if(editing||selected==null||fields.Count!=selected.Qty.Length)return;
            editing=true;
            try{
                int[] a=new int[fields.Count];
                long gold=0;
                bool tooLarge=false,unusual=false;
                for(int i=0;i<a.Length;i++){
                    var step=i==0?null:selected.Steps[i-1];
                    if(i>0&&step.Conversion){
                        fields[i].Text=(a[i-1]/step.InVolume).ToString();
                        if(a[i-1]%step.InVolume!=0)throw new ArgumentException("Enter an exact multiple of "+step.InVolume+" ingredients.");
                    }
                    if(!Int32.TryParse(fields[i].Text,out a[i])||a[i]<=0)throw new ArgumentException("Enter a positive whole quantity at each step.");
                    if(i==0)continue;
                    gold+=(long)a[i]*step.Fee;
                    if(step.Conversion)continue;
                    tooLarge|=a[i-1]*100m>step.InVolume*options.Share||a[i]*100m>step.OutVolume*options.Share;
                    unusual|=a[i]>a[i-1]*step.Rate*1.001m;
                }
                for(int i=1;i<a.Length;i++){
                    var q=selected.Steps[i-1];
                    captions[i].Text="0"+i+"   "+(q.Craft??"Pay")+" "+Files.N(a[i-1])+" "+q.From.Text+"   →   Get";
                }
                int net=a.Last()-a[0];
                L("Net").Text=(net>0?"+":"")+net+"c";L("Net").Foreground=net>0?Mint:Red;
                L("Balance").Text=(options.Budget+net)+"c";
                L("Cost").Text=Files.N(gold);L("Cost").ToolTip=Files.N(gold)+" gold";
                string warning=null;
                if(a[0]>options.Budget-options.Reserve)warning="This exceeds your available Chaos.";
                else if(options.GoldLimit>0&&gold>options.GoldLimit)warning="This exceeds your gold cap.";
                else if(net<=0)warning="No Chaos gain. You would still pay gold.";
                else if(tooLarge)warning="Beyond the volume limit. Verify full stock.";
                else if(unusual)warning="Better than the hourly rate. Verify this quote.";
                string state=a.SequenceEqual(selected.Qty)?"Target":"Edited";
                bool large=net>=0.4m*a[0];
                if(warning==null&&large)warning="Large gap. Verify every price and quantity in game.";
                L("Check").Text=state+"  ·  "+(100m*net/a[0]).ToString("0.#",Files.Inv)+"% return  ·  "+(options.Budget-a[0])+"c aside\n"+
                    (warning??"Check the final sale before placing the first order.");
                L("Check").Foreground=warning==null?Dim:Amber;
                verified=a;Btn("Copy").IsEnabled=net>0&&a[0]<=options.Budget-options.Reserve&&(options.GoldLimit==0||gold<=options.GoldLimit);
            }catch(ArgumentException e){
                verified=null; L("Net").Text=L("Balance").Text=L("Cost").Text="—";
                L("Check").Text=e.Message;L("Check").Foreground=Amber;Btn("Copy").IsEnabled=false;
            }finally{editing=false;}
        }
        internal string Orders(){
            if(selected==null||verified==null)return "";
            var a=verified;
            var text=new StringBuilder("Exile Ledger | "+Feeds.League+" | "+data.Time.ToString("u")+"\r\n");
            for(int i=0;i<selected.Steps.Length;i++){
                var e=selected.Steps[i];text.AppendLine((i+1)+". "+(e.Craft??"Have")+" "+a[i]+" "+e.From.Text+" → "+a[i+1]+" "+e.To.Text);
            }
            return text+"Gain "+(a.Last()-a[0])+"c | "+L("Cost").Text+" gold | Check all offers in game.";
        }
        void Copy(){
            try{Clipboard.SetText(Orders());Status("Order list copied. No order has been submitted.");}
            catch(Exception){Status("Clipboard busy. Try again.",true);}
        }
        static string Csv(string s){if(s.Length>0&&"=+-@\t\r".Contains(s[0]))s="'"+s;return "\""+s.Replace("\"","\"\"")+"\"";}
        internal string ToCsv(){
            var b=new StringBuilder("Snapshot UTC,League,Order targets,Cost c,Return c,Gain c,ROI percent,Gold,Balance c,Minimum item units per hour\r\n");
            foreach(var r in view)b.AppendLine(String.Join(",",data.Time.ToString("u"),Csv(Feeds.League),Csv(r.Sequence),r.Start,r.End,r.Gain,r.Roi.ToString("0.00",Files.Inv),r.Gold,options.Budget+r.Gain,r.Thin));
            return b.ToString();
        }
        void Export(){
            var dlg=new SaveFileDialog{Filter="CSV data|*.csv",FileName="Exile-Ledger-"+data.Time.ToString("yyyyMMdd-HHmm")+"-"+options.Budget+"c.csv"};
            if(dlg.ShowDialog(W)!=true)return;
            File.WriteAllText(dlg.FileName,ToCsv(),new UTF8Encoding(true));Status("Saved "+view.Count+" original targets.");
        }
        void Explain(){
            MessageBox.Show(W,"Hourly data\nPoE2Scout supplies exchange volumes for this league. Each ratio divides the two traded quantities. The price index adds poe.ninja’s 24 reference categories. Listings do not generate routes.\n\nLimits\nKeep aside sets your reserve. Zero gold cap means unlimited. The cushion reduces each exchange rate before rounding. Max volume limits your batch to a share of each side’s hourly volume. Min units checks the item side, or Exalted for Chaos / Exalted.\n\nRanking\nOne lot per route is shown at the selected sort. Profit is the gain in Chaos, ROI is gain divided by spend, gold efficiency favors fewer gold pieces per Chaos gained. The route volume is the thinnest exchange. Gold uses the bundled PoE2DB rates. Unknown fees are excluded.\n\nOrder check\nEdit the spend and the amount received at each step. Each output funds the next step. Always confirm the available stock, ratios and actual gold fees in game. Hourly averages do not show active buyers or sellers.\n\nAutomatic refresh runs while open. Close the app to stop. Only public market data is read. Local cache and settings are kept in "+Files.Root+".","Exile Ledger  ·  Guide");
        }
    }
}
