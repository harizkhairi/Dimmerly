using System.Threading.Tasks;
using System.Windows.Input;
using Media=System.Windows.Media;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

[assembly: AssemblyTitle("Dimmerly")]
[assembly: AssemblyProduct("Dimmerly")]
[assembly: AssemblyDescription("Hardware brightness control for Windows monitors")]

namespace Dimmerly {
    [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
    struct PhysicalMonitor {
        public IntPtr Handle;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst=128)] public string Description;
    }

    static class Native {
        public delegate bool MonitorProc(IntPtr monitor, IntPtr device, IntPtr rect, IntPtr data);
        [DllImport("user32.dll")] public static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr rect, MonitorProc callback, IntPtr data);
        [DllImport("dxva2.dll", SetLastError=true)] public static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr monitor, out uint count);
        [DllImport("dxva2.dll", CharSet=CharSet.Unicode, SetLastError=true)] public static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr monitor, uint count, [Out] PhysicalMonitor[] monitors);
        [DllImport("dxva2.dll", SetLastError=true)] public static extern bool GetMonitorBrightness(IntPtr monitor, out uint min, out uint current, out uint max);
        [DllImport("dxva2.dll", SetLastError=true)] public static extern bool SetMonitorBrightness(IntPtr monitor, uint value);
        [DllImport("dxva2.dll", SetLastError=true)] public static extern bool GetVCPFeatureAndVCPFeatureReply(IntPtr monitor, byte code, IntPtr type, out uint current, out uint max);
        [DllImport("dxva2.dll", SetLastError=true)] public static extern bool SetVCPFeature(IntPtr monitor, byte code, uint value);
        [DllImport("dxva2.dll", SetLastError=true)] public static extern bool DestroyPhysicalMonitor(IntPtr monitor);
        [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr icon);
    }

    sealed class Monitor : IDisposable {
        public IntPtr Handle;
        public string Name;
        public uint Minimum, Maximum, Current;
        public bool HighLevel;
        public bool Read() {
            uint min, current, max;
            if(Native.GetMonitorBrightness(Handle,out min,out current,out max) && max>min) {
                Minimum=min;Maximum=max;Current=current;HighLevel=true;return true;
            }
            if(Native.GetVCPFeatureAndVCPFeatureReply(Handle,0x10,IntPtr.Zero,out current,out max) && max>0) {
                Minimum=0;Maximum=max;Current=current;HighLevel=false;return true;
            }
            return false;
        }
        public int Percent {get {return (int)Math.Round(100.0*(Current-Minimum)/(Maximum-Minimum));}}
        public bool Set(int percent) {
            uint raw=Minimum+(uint)Math.Round((Maximum-Minimum)*percent/100.0);
            bool success=HighLevel?Native.SetMonitorBrightness(Handle,raw):Native.SetVCPFeature(Handle,0x10,raw);
            if(success)Current=raw;
            return success;
        }
        public void Dispose(){if(Handle!=IntPtr.Zero){Native.DestroyPhysicalMonitor(Handle);Handle=IntPtr.Zero;}}
        public override string ToString(){return Name;}
    }

    class Program {
        readonly Window window;
        readonly ComboBox choice;
        readonly Slider slider;
        readonly Button[] presets;
        readonly Forms.NotifyIcon tray;
        readonly DispatcherTimer throttle=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(80)};
        readonly List<Monitor> monitors=new List<Monitor>();
        bool syncing, busy, exiting, refreshPending, pending, connected;
        int requested, detected, wheel;
        string model="";
        T Find<T>(string name) where T:class {return (T)window.FindName(name);}
        static Media.Color Blend(int a,int b,double t){
            t=Math.Max(0,Math.Min(1,t));
            Func<int,byte> channel=shift=>(byte)Math.Round(((a>>shift)&255)*(1-t)+((b>>shift)&255)*t);
            return Media.Color.FromRgb(channel(16),channel(8),channel(0));
        }
        void Paint(int percent){
            Find<TextBlock>("Value").Text=percent.ToString();
            Find<TextBlock>("Unit").Visibility=Visibility.Visible;
            for(int i=0;i<4;i++)presets[i].Tag=(i+1)*25==percent?"active":null;
            double t=percent/100.0;
            double dawn=Math.Min(1,t*2), day=Math.Max(0,t*2-1);
            Func<int,int,int,Media.Color> sky=(n,m,d)=>t<=.5?Blend(n,m,dawn):Blend(m,d,day);
            Find<Media.GradientStop>("SkyTop").Color=sky(0x172341,0x464464,0x355D89);
            Find<Media.GradientStop>("SkyMid").Color=sky(0x40567F,0xDE8C73,0xFFBE78);
            Find<Media.GradientStop>("SkyBottom").Color=sky(0xB28AA7,0xFFCC89,0xFFF5BE);
            var glow=sky(0x7993D3,0xFFBE81,0xFFDF87);
            Find<Media.GradientStop>("Glow").Color=glow;
            glow.A=0;
            Find<Media.GradientStop>("Fade").Color=glow;
            Find<System.Windows.Shapes.Path>("Far").Fill=new Media.SolidColorBrush(sky(0x515F86,0xA56968,0xB77A54));
            Find<System.Windows.Shapes.Path>("Middle").Fill=new Media.SolidColorBrush(sky(0x344260,0x66475D,0x75515A));
            Find<System.Windows.Shapes.Path>("Near").Fill=new Media.SolidColorBrush(sky(0x242E46,0x372F45,0x40384A));
            Find<Canvas>("Stars").Opacity=Math.Max(0,1-2.4*t);
            Find<System.Windows.Shapes.Path>("Moon").Opacity=Math.Max(0,1-3.0*t);
            Find<System.Windows.Shapes.Ellipse>("Sun").Opacity=Math.Min(1,3.0*t);
            Canvas.SetTop(Find<Canvas>("Orb"),87+14*Math.Sin(t*Math.PI)-14*t);
            Find<Button>("Minus").IsEnabled=connected && percent>0;
            Find<Button>("Plus").IsEnabled=connected && percent<100;
        }
        void Status(string message,int color,bool hint=true){
            Find<TextBlock>("Status").Text=message;
            Find<System.Windows.Shapes.Ellipse>("Dot").Fill=new Media.SolidColorBrush(Blend(color,color,0));
            Find<StackPanel>("Hint").Visibility=hint?Visibility.Visible:Visibility.Collapsed;
        }
        void Enable(bool on){
            connected=on;
            slider.IsEnabled=on;
            foreach(var b in presets)b.IsEnabled=on;
            if(!on){
                Find<Button>("Minus").IsEnabled=Find<Button>("Plus").IsEnabled=false;
                Find<TextBlock>("Value").Text="—";
                Find<TextBlock>("Unit").Visibility=Visibility.Hidden;
                foreach(var b in presets)b.Tag=null;
            }
        }
        static string ReadModel(){
            try {
                using(var search=new System.Management.ManagementObjectSearcher(@"root\wmi","SELECT Active, UserFriendlyName FROM WmiMonitorID"))
                using(var rows=search.Get()){
                    foreach(System.Management.ManagementObject row in rows){
                        if(!(bool)row["Active"])continue;
                        var chars=row["UserFriendlyName"] as ushort[];
                        if(chars!=null)return new string(Array.ConvertAll(chars,c=>(char)c)).Trim('\0',' ');
                    }
                }
            } catch(Exception){}
            return "";
        }
        // Only the serialized worker accesses native monitor handles.
        void Release(){
            foreach(var m in monitors)m.Dispose();
            monitors.Clear();
        }
        void Scan(){
            Release();
            detected=0;
            Native.EnumDisplayMonitors(IntPtr.Zero,IntPtr.Zero,delegate(IntPtr display,IntPtr dc,IntPtr rect,IntPtr data){
                uint count;
                if(!Native.GetNumberOfPhysicalMonitorsFromHMONITOR(display,out count)||count==0)return true;
                var found=new PhysicalMonitor[count];
                if(!Native.GetPhysicalMonitorsFromHMONITOR(display,count,found))return true;
                foreach(var item in found){
                    detected++;
                    string label="Display "+detected;
                    if(!String.IsNullOrWhiteSpace(item.Description) && item.Description!="Generic PnP Monitor")label+=" · "+item.Description;
                    var monitor=new Monitor {Handle=item.Handle,Name=label};
                    if(monitor.Read())monitors.Add(monitor);else monitor.Dispose();
                }
                return true;
            },IntPtr.Zero);
            if(detected==1 && monitors.Count==1){
                if(String.IsNullOrEmpty(model))model=ReadModel();
                if(!String.IsNullOrEmpty(model))monitors[0].Name=model;
            }
        }
        class Result {
            public string[] Names;
            public int Index, Percent;
            public string Warning;
            public bool DropQueue;
        }
        Result ProcessRequest(int index,int? target){
            string warning=null;
            bool drop=false;
            if(!target.HasValue){
                model="";Scan();
            }else{
                int n=target.Value;
                Monitor m=monitors[index];
                if(!m.Set(n) || !m.Read() || m.Percent!=n){
                    bool single=detected==1 && monitors.Count==1;
                    Scan();
                    if(!single || detected!=1 || monitors.Count!=1){
                        drop=true;
                        warning="Displays changed. Check the display and try again.";
                    }else{
                        m=monitors[0];index=0;
                        if(m.Percent!=n){
                            m.Set(n);
                            if(!m.Read()){Release();drop=true;}
                            else if(m.Percent!=n)warning="Requested "+n+"%. Display reports "+m.Percent+"%.";
                        }
                    }
                }
            }
            if(index<0 || index>=monitors.Count)index=0;
            return new Result {Names=monitors.ConvertAll(m=>m.Name).ToArray(),Index=index,
                Percent=monitors.Count==0?0:monitors[index].Percent,Warning=warning,DropQueue=drop};
        }
        void Refresh(){
            refreshPending=true;
            if(!busy && !pending)Pump();
        }
        // While a hardware write is in flight, keep just the newest slider position.
        async void Pump(){
            throttle.Stop();
            if(busy || exiting || (!pending && !refreshPending))return;
            busy=true;
            int index=choice.SelectedIndex;
            int? target=pending?(int?)requested:null;
            pending=false;
            if(!target.HasValue){
                refreshPending=false;
                Enable(false);
                Status("Connecting…",0xFFCC84);
            }
            choice.IsEnabled=false;
            Find<Button>("Refresh").IsEnabled=false;
            Result result;
            try{
                result=await Task.Run(()=>ProcessRequest(index,target));
            }catch(Exception){
                result=new Result{Names=new string[0],DropQueue=true};
            }
            busy=false;
            if(exiting){Finish();return;}
            if(result.DropQueue || result.Names.Length==0)pending=false;
            syncing=true;
            choice.ItemsSource=result.Names;
            choice.SelectedIndex=result.Names.Length>0?result.Index:-1;
            choice.Visibility=result.Names.Length>1?Visibility.Visible:Visibility.Collapsed;
            var label=Find<TextBlock>("Device");
            label.Visibility=result.Names.Length>1?Visibility.Collapsed:Visibility.Visible;
            label.Text=result.Names.Length>0?result.Names[result.Index]:"Display offline";
            choice.IsEnabled=true;
            Find<Button>("Refresh").IsEnabled=true;
            if(result.Names.Length==0){
                Enable(false);
                Status("Wake your display, then press F5 to reconnect.",0xFFAB85,false);
                tray.Text="Dimmerly · Display offline";
            }else{
                Enable(true);
                tray.Text="Dimmerly · "+result.Percent+"%";
                if(!pending){
                    slider.Value=result.Percent;
                    Paint(result.Percent);
                    if(result.Warning!=null)Status(result.Warning,0xFFAB85,false);
                    else Status(target.HasValue?"Brightness confirmed":"Connected",0x77DBB1);
                }
            }
            syncing=false;
            if(pending || refreshPending)Pump();
        }
        void Adjust(int percent){
            if(!connected || exiting)return;
            percent=Math.Max(0,Math.Min(100,percent));
            syncing=true;slider.Value=percent;syncing=false;
            requested=percent;
            pending=true;
            Paint(percent);
            Status("Adjusting…",0xFFCE84);
            if(!busy && !throttle.IsEnabled)throttle.Start();
        }
        Program() {
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("layout"))window=(Window)XamlReader.Load(stream);
            choice=Find<ComboBox>("Monitors");
            slider=Find<Slider>("Level");
            presets=Array.ConvertAll(new[]{"Low","Medium","High","Maximum"},s=>Find<Button>(s));
            for(int i=0;i<presets.Length;i++){
                int percent=(i+1)*25;
                presets[i].Click+=(s,e)=>Adjust(percent);
            }
            throttle.Tick+=(s,e)=>Pump();
            choice.SelectionChanged+=(s,e)=>{if(!syncing && choice.SelectedIndex>=0){pending=false;Refresh();}};
            // Clicking the track and dragging the thumb both work in a single gesture.
            double grab=0;
            Action<MouseEventArgs> seek=e=>{
                double width=Math.Max(1,slider.ActualWidth-24);
                int n=(int)Math.Round((e.GetPosition(slider).X-grab-12)*100/width);
                n=Math.Max(0,Math.Min(100,n));
                if(n!=(int)slider.Value)Adjust(n);
            };
            slider.PreviewMouseLeftButtonDown+=(s,e)=>{
                double dx=e.GetPosition(slider).X-12-(slider.ActualWidth-24)*slider.Value/100;
                grab=Math.Abs(dx)<=11?dx:0;
                slider.Focus();slider.CaptureMouse();seek(e);e.Handled=true;
            };
            slider.PreviewMouseMove+=(s,e)=>{
                if(slider.IsMouseCaptured && e.LeftButton==MouseButtonState.Pressed)seek(e);
            };
            slider.PreviewMouseLeftButtonUp+=(s,e)=>{
                if(!slider.IsMouseCaptured)return;
                seek(e);slider.ReleaseMouseCapture();e.Handled=true;
            };
            slider.ValueChanged+=(s,e)=>{if(!syncing)Adjust((int)Math.Round(slider.Value));};
            Find<Button>("Minus").Click+=(s,e)=>Adjust((int)slider.Value-5);
            Find<Button>("Plus").Click+=(s,e)=>Adjust((int)slider.Value+5);
            Find<Button>("Refresh").Click+=(s,e)=>Refresh();
            Find<Button>("Close").Click+=(s,e)=>window.Hide();
            Find<Grid>("Header").MouseLeftButtonDown+=(s,e)=>{
                if(e.ButtonState==MouseButtonState.Pressed && !choice.IsMouseOver)window.DragMove();
            };
            window.PreviewMouseWheel+=(s,e)=>{
                if(!connected || choice.IsMouseOver || choice.IsDropDownOpen)return;
                wheel+=e.Delta;
                int steps=wheel/120;wheel%=120;
                if(steps!=0)Adjust((int)slider.Value+steps*5);
                e.Handled=true;
            };
            window.PreviewKeyDown+=(s,e)=>{
                if(choice.IsDropDownOpen || Keyboard.Modifiers!=ModifierKeys.None)return;
                if(e.Key==Key.Escape){window.Hide();e.Handled=true;return;}
                if(e.Key==Key.F5){Refresh();e.Handled=true;return;}
                if(choice.IsKeyboardFocusWithin || !connected)return;
                int n=(int)slider.Value;
                switch(e.Key){
                    case Key.Up:case Key.Right:n++;break;
                    case Key.Down:case Key.Left:n--;break;
                    case Key.PageUp:n+=10;break;
                    case Key.PageDown:n-=10;break;
                    case Key.Add:case Key.OemPlus:n+=5;break;
                    case Key.Subtract:case Key.OemMinus:n-=5;break;
                    case Key.Home:n=0;break;
                    case Key.End:n=100;break;
                    default:return;
                }
                Adjust(n);e.Handled=true;
            };
            window.Closing+=(s,e)=>{if(!exiting){e.Cancel=true;window.Hide();}};
            var menu=new Forms.ContextMenuStrip();
            menu.Items.Add("Open Dimmerly",null,(s,e)=>Open());
            menu.Items.Add("Exit",null,(s,e)=>Exit());
            tray=new Forms.NotifyIcon {Icon=CreateIcon(),Text="Dimmerly",Visible=true,ContextMenuStrip=menu};
            window.Icon=System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(tray.Icon.Handle,Int32Rect.Empty,System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
            tray.MouseClick+=(s,e)=>{if(e.Button==Forms.MouseButtons.Left)Open();};
            Paint(0);Enable(false);
        }
        void Open(){
            if(exiting)return;
            if(!window.IsVisible){
                var area=SystemParameters.WorkArea;
                window.Left=area.Right-window.Width-10;
                window.Top=area.Bottom-window.Height-10;
                window.Show();
            }
            window.Activate();
            wheel=0;
            Refresh();
        }
        void Exit(){
            exiting=true;throttle.Stop();
            tray.Visible=false;tray.Dispose();
            window.Hide();
            if(!busy)Finish();
        }
        void Finish(){
            Release();
            window.Close();Application.Current.Shutdown();
        }
        static Icon CreateIcon(){
            using(var bitmap=new Bitmap(32,32))
            using(var graphics=Graphics.FromImage(bitmap)){
                graphics.SmoothingMode=SmoothingMode.AntiAlias;
                graphics.Clear(Color.Transparent);
                using(var pen=new Pen(Color.FromArgb(245,203,114),3)){
                    for(int i=0;i<8;i++){
                        double angle=i*Math.PI/4;
                        graphics.DrawLine(pen,16+(int)Math.Round(12*Math.Cos(angle)),16+(int)Math.Round(12*Math.Sin(angle)),16+(int)Math.Round(15*Math.Cos(angle)),16+(int)Math.Round(15*Math.Sin(angle)));
                    }
                }
                using(var brush=new SolidBrush(Color.FromArgb(245,203,114)))graphics.FillEllipse(brush,9,9,14,14);
                IntPtr handle=bitmap.GetHicon();
                var icon=(Icon)Icon.FromHandle(handle).Clone();
                Native.DestroyIcon(handle);
                return icon;
            }
        }
        [STAThread] static void Main(string[] args){
            try {
                bool first;
                using(var show=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.AutoReset,
                    @"Local\BrightnessControl.Show.75A93F2D",out first)){
                    bool silent=args.Length>0 && args[0]=="--tray";
                    if(!first){if(!silent)show.Set();return;}
                    var app=new Application {ShutdownMode=ShutdownMode.OnExplicitShutdown};
                    var program=new Program();
                    var wait=System.Threading.ThreadPool.RegisterWaitForSingleObject(show,
                        (s,t)=>app.Dispatcher.BeginInvoke(new Action(program.Open)),null,-1,false);
                    app.Startup+=(s,e)=>{if(!silent)program.Open();};
                    try{app.Run();}finally{wait.Unregister(null);}
                }
            }
            catch(Exception e){File.WriteAllText(Path.Combine(Path.GetTempPath(),"dimmerly-error.txt"),e.ToString());MessageBox.Show(e.GetBaseException().Message,"Dimmerly",MessageBoxButton.OK,MessageBoxImage.Error);}
        }
    }
}



