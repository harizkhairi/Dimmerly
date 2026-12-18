using System;
using System.Collections.Generic;
using System.Linq;
namespace Dimmerly {
    class Check {
        static void Assert(bool ok){if(!ok)throw new Exception("Assertion failed");}
        [STAThread] static int Main(string[] args){
            Assert(Displays.Identity(@"\\?\DISPLAY#ABC123#5&3124&0&UID125#{555}")==Displays.Identity(@"DISPLAY\ABC123\5&3124&0&UID125_0"));
            Assert(Displays.Identity(@"DISPLAY\XYZ\5&3124&0&UID126_0")!=Displays.Identity(@"DISPLAY\XYZ\5&3124&0&UID125_0"));
            Assert(Displays.Closest(39,new byte[]{0,10,20,40,70,100})==40);
            Assert(Displays.Closest(63,null)==63);
            var a=new Monitor{Key="a",Minimum=0,Maximum=20,Current=14};
            var b=new Monitor{Key="b",Minimum=0,Maximum=100,Current=41};
            Assert(a.Step(39)==40 && a.Percent==70 && a.SupportedSteps().Length==21);
            Assert(Displays.Selection(new List<Monitor>{b,a},"a")==1);
            Assert(Displays.Selection(new List<Monitor>{b},"a")==-1);
            Assert(Displays.Selection(new List<Monitor>{a,a},"a")==-1);
            Assert(Shade.Alpha(100)==0 && Shade.Alpha(0)==.75 && Shade.Alpha(50)==.375);
            Console.WriteLine("PASS: WMI identity matching, laptop steps, multi-display reordering, removal and shade limits.");
            if(args.Length>0 && args[0]=="--inspect"){
                using(var layout=System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("layout")){
                    var window=(System.Windows.Window)System.Windows.Markup.XamlReader.Load(layout);
                    Assert(window.FindName("Monitors")!=null);
                }
                using(var shade=new Shade()){Assert(!shade.ShowInTaskbar && shade.TopMost);}
                Console.WriteLine("PASS: embedded panel and software layer initialization");
                foreach(bool soft in new[]{false,true}){
                    var screens=Displays.Detect(soft);
                    foreach(var m in screens){
                        Console.WriteLine("Mode="+(m.Software?"Software":m.Panel!=null?"Internal":"DDC/CI")+" level="+m.Percent+" stableID="+m.Retry+" name="+m.Name);
                        m.Dispose();
                    }
                }
            }
            return 0;
        }
    }
}