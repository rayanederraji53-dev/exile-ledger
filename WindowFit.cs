using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace ExileLedger {
    // Keep native window and monitor rectangles in the same coordinate space.
    // Only WPF's minimum dimensions are expressed in device-independent units.
    internal sealed class WindowFit {
        [StructLayout(LayoutKind.Sequential)]
        struct Bounds {
            public int Left,Top,Right,Bottom;
            public int Width {get{return Right-Left;}}
            public int Height {get{return Bottom-Top;}}
        }
        [StructLayout(LayoutKind.Sequential)]
        struct MonitorInfo {
            public int Size;
            public Bounds Monitor,Work;
            public int Flags;
        }
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr hwnd,int flags);
        [DllImport("user32.dll",CharSet=CharSet.Auto)] static extern bool GetMonitorInfo(IntPtr monitor,ref MonitorInfo info);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd,out Bounds bounds);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int width,int height,uint flags);
        const int Nearest=2;
        const uint KeepZOrderAndActivation=0x0004|0x0010;
        readonly Window window;
        readonly double minWidth,minHeight;
        readonly HwndSource source;
        IntPtr monitor;
        bool moving,pending;

        public static void Attach(Window window) {
            window.SourceInitialized+=(s,e)=>new WindowFit(window);
        }
        WindowFit(Window w) {
            window=w;
            minWidth=w.MinWidth; minHeight=w.MinHeight;
            source=HwndSource.FromHwnd(new WindowInteropHelper(w).Handle);
            source.AddHook(OnMessage);
            w.LocationChanged+=(s,e)=>{
                if(!moving && MonitorFromWindow(source.Handle,Nearest)!=monitor)Schedule();
            };
            w.StateChanged+=(s,e)=>Schedule();
            Fit(true);
        }
        IntPtr OnMessage(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp,ref bool handled) {
            switch(msg) {
                case 0x0231: moving=true;break; // WM_ENTERSIZEMOVE
                case 0x0232: moving=false;Schedule();break; // WM_EXITSIZEMOVE
                case 0x007E: // WM_DISPLAYCHANGE
                case 0x02E0: // WM_DPICHANGED
                case 0x001A: Schedule();break; // WM_SETTINGCHANGE (includes taskbar changes)
            }
            return IntPtr.Zero;
        }
        void Schedule() {
            if(moving||pending)return;
            pending=true;
            window.Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(()=>{
                pending=false;
                if(!moving && !source.IsDisposed)Fit(false);
            }));
        }
        void Fit(bool center) {
            if(window.WindowState!=WindowState.Normal)return;
            IntPtr hwnd=source.Handle;
            monitor=MonitorFromWindow(hwnd,Nearest);
            var info=new MonitorInfo{Size=Marshal.SizeOf(typeof(MonitorInfo))};
            Bounds rect;
            if(!GetMonitorInfo(monitor,ref info)||!GetWindowRect(hwnd,out rect))return;
            var area=info.Work;
            if(area.Width<=0||area.Height<=0)return;
            var dpi=source.CompositionTarget.TransformToDevice;
            window.MinWidth=Math.Min(minWidth,Math.Floor(area.Width/dpi.M11));
            window.MinHeight=Math.Min(minHeight,Math.Floor(area.Height/dpi.M22));
            int width=Math.Min(rect.Width,area.Width),height=Math.Min(rect.Height,area.Height);
            int x=center?area.Left+(area.Width-width)/2:Math.Max(area.Left,Math.Min(rect.Left,area.Right-width));
            int y=center?area.Top+(area.Height-height)/2:Math.Max(area.Top,Math.Min(rect.Top,area.Bottom-height));
            if(x!=rect.Left||y!=rect.Top||width!=rect.Width||height!=rect.Height)
                SetWindowPos(hwnd,IntPtr.Zero,x,y,width,height,KeepZOrderAndActivation);
        }
    }
}
