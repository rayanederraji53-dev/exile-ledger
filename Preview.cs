using System;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using Screen=System.Windows.Forms.Screen;
namespace ExileLedger {
    class Preview {
        static void Assert(bool ok,string label){if(!ok)throw new Exception(label);}
        static void CheckLayout(Desktop d) {
            var root=d.Find<Grid>("Viewport");
            bool trading=d.Find<Grid>("Trading").Visibility==Visibility.Visible;
            var names=trading?new[]{"Budget","Reserve","Gold","Buffer","Volume","Share","Reset","Search","Type","Sort","Trades","Restore","Scroll","Copy","Export"}
                             :new[]{"Lookup","Categories","AllItems"};
            foreach(string name in names.Concat(new[]{"Flips","Index","Reload","Hour","Age","Help","Status"})){
                var c=d.Find<FrameworkElement>(name);
                Rect box=c.TransformToAncestor(root).TransformBounds(new Rect(c.RenderSize));
                Assert(box.Width>0 && box.Height>0 && box.Left>=-1 && box.Top>=-1 &&
                    box.Right<=root.ActualWidth+1 && box.Bottom<=root.ActualHeight+1,
                    name+" outside "+root.RenderSize+" at "+box);
            }
            var stage=d.Find<Grid>("Stage");
            var bounds=stage.TransformToAncestor(root).TransformBounds(new Rect(stage.RenderSize));
            Assert(root.ActualWidth-bounds.Width<=50 && root.ActualHeight-bounds.Height<=30,"unused space after resize");
            if(trading)Assert(d.Find<ScrollViewer>("Scroll").ActualHeight>=90,"order area too short");
        }
        static void Render(Desktop d,string name,int w,int h) {
            var root=(FrameworkElement)d.W.Content;
            root.Measure(new Size(w,h));root.Arrange(new Rect(0,0,w,h));root.UpdateLayout();
            CheckLayout(d);
            var bmp=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);bmp.Render(root);
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));
            using(var f=File.Create("build/"+name+".png"))encoder.Save(f);
        }
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd,int key,ref int value,int size);
        [StructLayout(LayoutKind.Sequential)]
        struct Edges {public int Left,Top,Right,Bottom;}
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd,out Edges rect);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int width,int height,uint flags);
        static void CheckWindow(Desktop d,Screen target,string action) {
            var w=d.W;
            w.Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(()=>{}));
            w.UpdateLayout();
            var hwnd=new WindowInteropHelper(w).Handle;
            Edges edges;
            Assert(GetWindowRect(hwnd,out edges),"native window bounds");
            var box=System.Drawing.Rectangle.FromLTRB(edges.Left,edges.Top,edges.Right,edges.Bottom);
            var screen=Screen.FromHandle(hwnd);
            var work=screen.WorkingArea;
            Console.WriteLine("{0} {1} work {2} frame {3} content {4}",action,screen.DeviceName,work,box,d.Find<Grid>("Viewport").RenderSize);
            Assert(target==null||screen.DeviceName==target.DeviceName,"unexpected monitor");
            if(w.WindowState==WindowState.Normal)Assert(work.Contains(box),"window beyond working area");
            else Assert(box.Contains(work),"maximize did not fill working area");
            CheckLayout(d);
        }
        // Optional integration test. Keep native chrome and sizing while hiding the test window.
        static void WindowTest(Desktop d,Screen launch) {
            var w=d.W;
            w.ShowInTaskbar=false; w.ShowActivated=false;
            if(launch!=null){
                w.WindowStartupLocation=WindowStartupLocation.Manual;
                w.Left=launch.WorkingArea.Left; w.Top=launch.WorkingArea.Top;
            }
            var hwnd=new WindowInteropHelper(w).EnsureHandle();
            int cloak=1;
            Assert(DwmSetWindowAttribute(hwnd,13,ref cloak,4)==0,"could not hide test window");
            try {
                w.Show();
                CheckWindow(d,launch,"Launch");
                if(launch!=null)return;
                foreach(var screen in Screen.AllScreens.OrderByDescending(s=>s.WorkingArea.Width)){
                    var area=screen.WorkingArea;
                    if(screen.DeviceName!=Screen.FromHandle(hwnd).DeviceName) {
                        Assert(SetWindowPos(hwnd,IntPtr.Zero,area.X,area.Y,1280,835,0x14),"move test window");
                        CheckWindow(d,screen,"Move");
                    }
                    w.Width=w.MinWidth; w.Height=w.MinHeight;
                    CheckWindow(d,screen,"Shrink");
                    w.WindowState=WindowState.Maximized;
                    CheckWindow(d,screen,"Maximize");
                    w.WindowState=WindowState.Normal;
                    CheckWindow(d,screen,"Restore");
                }
            } finally {w.Close();}
        }
        [STAThread] public static int Main(string[] args){
            try{
                var app=new Application();
                var ui=new Desktop(true);ui.Recompute();
                if(args.Contains("--window-test")){
                    app.ShutdownMode=ShutdownMode.OnExplicitShutdown;
                    WindowTest(ui,null);
                    if(Screen.AllScreens.Length>1) {
                        var small=new Desktop(true); small.Recompute();
                        WindowTest(small,Screen.AllScreens.OrderBy(s=>s.WorkingArea.Width).First());
                    }
                    app.Shutdown();return 0;
                }
                Render(ui,"routes",1240,785);
                Render(ui,"second",1008,681);
                Assert(ui.Find<ScrollViewer>("Scroll").ScrollableHeight==0,"order rows on small display");
                Render(ui,"minimum",724,451);
                var scroll=ui.Find<ScrollViewer>("Scroll");
                scroll.ScrollToBottom();scroll.UpdateLayout();
                Assert(scroll.VerticalOffset>0&&scroll.VerticalOffset>=scroll.ScrollableHeight-1,"last order reachable");
                scroll.ScrollToHome();scroll.UpdateLayout();
                Render(ui,"short",1240,451);
                Render(ui,"narrow",724,785);
                Render(ui,"large",1920,1000);
                Render(ui,"restored",1240,785);
                Assert(File.ReadAllBytes("build/routes.png").SequenceEqual(File.ReadAllBytes("build/restored.png")),"restore layout");
                var list=ui.Find<ListBox>("Trades");
                Console.WriteLine("Route results "+list.Items.Count+" Categories "+ui.Find<ListBox>("Categories").Items.Count);
                Assert(list.Items.Count>0,"empty");
                Assert(ui.Orders().Contains("Chaos Orb"),"orders");
                Assert(ui.ToCsv().Contains("Chaos Orb"),"csv");
                var steps=ui.Find<StackPanel>("Steps");
                var last=(DockPanel)steps.Children[steps.Children.Count-1];
                var field=(TextBox)last.Children[0];
                field.Text="1";
                Assert(!ui.Find<Button>("Copy").IsEnabled,"loss warning");
                ui.Find<Button>("Restore").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert(ui.Find<Button>("Copy").IsEnabled,"recovery");
                ui.Find<TextBox>("Budget").Text="6";ui.Recompute();
                Render(ui,"small",1030,615);
                ui.Find<TextBox>("Budget").Text="0";ui.Recompute();Assert(list.Items.Count==0,"invalid budget");
                ui.Find<TextBox>("Budget").Text="21";ui.Recompute();
                ui.Find<Button>("Index").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Render(ui,"prices",1240,785);
                Render(ui,"price-small",1008,681);
                Render(ui,"price-min",724,451);
                Assert(ui.Find<ListBox>("AllItems").Items.Count>900,"index");
                var priceRows=ui.Find<ListBox>("AllItems").Items.Cast<PriceRow>().ToArray();
                var src=Snapshot.Load(Files.Read("sample"));
                var pair=src.Pairs.Single(q=>q.A.ApiId=="chaos"&&q.B.ApiId=="exalted"||q.A.ApiId=="exalted"&&q.B.ApiId=="chaos");
                decimal exPerChaos=pair.A.ApiId=="chaos"?(decimal)pair.Y/pair.X:(decimal)pair.X/pair.Y;
                Assert(priceRows.Single(r=>r.Name=="Chaos Orb").Exalted==Files.Rate(exPerChaos),"ex per chaos");
                Assert(priceRows.Single(r=>r.Name=="Exalted Orb").Chaos==Files.Rate(1m/exPerChaos),"chaos per ex");
                Assert(ui.Find<ListBox>("Categories").Items.Count==25,"all categories");
                ui.Find<TextBox>("Lookup").Text="Soul Core of Tacati";
                Assert(ui.Find<ListBox>("AllItems").Items.Count>0,"price search");
                ui.Find<Button>("Flips").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                ui.Find<TextBox>("Search").Text="Soul Core of Tacati";
                Assert(list.Items.Count>0,"route search");
                ui.Find<TextBox>("Search").Clear();
                ui.Find<TextBox>("Reserve").Text="16";ui.Recompute();
                Assert(list.Items.Cast<Route>().All(r=>r.Start<=5),"reserve results");
                ui.Find<TextBox>("Gold").Text="1";ui.Recompute();
                Assert(list.Items.Count==0,"no candidates");
                Console.WriteLine("UI checks passed.");
                app.Shutdown();return 0;
            }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
        }
    }
}
