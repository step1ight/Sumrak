using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Diagnostics;
using System.Collections.Generic;

namespace Nocturne
{
    internal partial class AppWindow
    {
        [DllImport("user32.dll")] static extern IntPtr GetThreadDesktop(uint thread);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetUserObjectInformation(IntPtr h,int n,StringBuilder b,int len,out int needed);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint msg, IntPtr wParam,IntPtr lParam);
        [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
        static void Assert(bool result,string message)
        {
            if (!result)throw new Exception("FAILED: "+message);
            Console.WriteLine("PASS  "+message);
        }
        [STAThread]
        public static int Main(string[] args)
        {
            var text=new StringBuilder(300);
            int size;
            if(!GetUserObjectInformation(GetThreadDesktop(GetCurrentThreadId()),2,text,600,out size) || !text.ToString().StartsWith("SumrakTest"))return 96;
            Thread.CurrentThread.CurrentUICulture=new System.Globalization.CultureInfo("ru-RU");
            Console.OutputEncoding=Encoding.UTF8;
            if(args.Contains("external")) {
                var s=System.Windows.Forms.Screen.PrimaryScreen.WorkingArea;
                using(var form=new System.Windows.Forms.Form {
                    Text="Return test",StartPosition=System.Windows.Forms.FormStartPosition.Manual,
                    Bounds=new System.Drawing.Rectangle(s.Left+156,s.Top+111,653,404)
                }) {
                    form.Show();Console.WriteLine(form.Handle.ToInt64());Console.Out.Flush();
                    var quit=System.Threading.Tasks.Task.Run(()=>Console.ReadLine());
                    var watch=Stopwatch.StartNew();
                    while(!quit.IsCompleted && watch.ElapsedMilliseconds<18000) {
                        System.Windows.Forms.Application.DoEvents();Thread.Sleep(8);
                    }
                    return 0;
                }
            }
            Console.WriteLine("Desktop "+text);
            try {
                var app=new Application {ShutdownMode=ShutdownMode.OnMainWindowClose};
                string store=System.IO.Path.GetFullPath("work/tests/test-"+Guid.NewGuid().ToString("N")+".xml");
                string startDir=System.IO.Path.GetFullPath("work/tests/startup-sandbox");
                Directory.CreateDirectory(startDir);
                var isolated=new StartupLink(startDir);
                if(isolated.Enabled)isolated.Set(false);
                if(args.Contains("background")) {
                    var prefs=new Settings{English=true,Idle=true,IdleSeconds=1};
                    foreach(var d in DisplayInfo.Read()) {
                        prefs.IdleTargets.Add(d.Id);
                        prefs.For(d.Id).Timed=true;
                    }
                    prefs.Write(store);
                    var bg=new AppWindow(null,store,startDir);
                    app.MainWindow=bg;
                    bg.StartInTray();
                    Assert(!bg.IsVisible && bg.tray.Visible && bg.keys.Get(Shortcuts.Rescue)!=0,"silent startup in tray + rescue");
                    Assert(bg.curtains.Count==0 && bg.session.Active.Count==0 && bg.awaitFirstInput,"startup leaves screens lit");
                    var testTimer=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(1500)};
                    testTimer.Tick+=delegate {
                        testTimer.Stop();
                        Assert(bg.curtains.Count==0,"no immediate idle on startup");
                        bg.OpenApp();
                        Assert(bg.IsVisible && bg.Title=="Sumrak","opening hidden window");
                        bg.Toggle(Settings.Group);
                        bg.Toggle(bg.displays[0].Id);
                        bg.Save();
                        Assert(bg.curtains.Count>0,"saving preferences while blanked");
                        var next=new AppWindow(null,store,startDir);
                        next.StartInTray();
                        Assert(next.session.Active.Count==0 && next.curtains.Count==0,"restart ignores blackout state");
                        next.Close();
                        bg.Close();
                    };
                    testTimer.Start();
                    return app.Run();
                }
                var w=new AppWindow(null,store,startDir);
                w.ContentRendered+=delegate{
                    w.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(delegate{
                        try {w.Tests(args);}
                        catch(Exception ex) {Console.Error.WriteLine(ex); w.Cleanup(); app.Shutdown(1);}
                    }));
                };
                return app.Run(w);
            } catch(Exception ex) {Console.Error.WriteLine(ex);return 2;}
        }
        void Snapshot(string name)
        {
            UpdateLayout();
            var image=new RenderTargetBitmap((int)ActualWidth,(int)ActualHeight,96,96,PixelFormats.Pbgra32);
            image.Render(this);
            var enc=new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(image));
            using(var f=File.Create("work/tests/"+name+".png"))enc.Save(f);
        }
        static void Wait(int ms)
        {
            var frame=new DispatcherFrame();
            var timer=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(ms)};
            timer.Tick+=delegate {timer.Stop();frame.Continue=false;};timer.Start();Dispatcher.PushFrame(frame);
        }
        static IEnumerable<T> Children<T>(DependencyObject root) where T:DependencyObject
        {
            if(root is T)yield return root as T;
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++)
                foreach(var item in Children<T>(VisualTreeHelper.GetChild(root,i))) yield return item;
        }
        void Click(string label)
        {
            UpdateLayout();
            var b=Children<Button>(backdrop).FirstOrDefault(x=>x.IsVisible && System.Windows.Automation.AutomationProperties.GetName(x)==label);
            Assert(b!=null && b.IsEnabled, "Click "+label);
            b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            UpdateLayout();
        }
        void CheckAbout(string heading)
        {
            UpdateLayout();
            var labels=Children<TextBlock>(backdrop).Where(t=>t.IsVisible).Select(t=>t.Text);
            Assert(labels.Contains(heading),"About heading: "+heading);
            Assert(labels.Any(s=>s.StartsWith("v"+typeof(AppWindow).Assembly.GetName().Version.ToString(3)+" ",StringComparison.Ordinal) && s.Contains("step1ight")),"About subtitle: "+heading);
            Assert(Children<Button>(backdrop).Any(b=>b.IsVisible && b.IsEnabled && b.Content as string=="https://github.com/step1ight/Sumrak"),"About repository: "+heading);
        }
        static System.Drawing.Rectangle BoundsOf(IntPtr hwnd)
        {
            NativeRect r;
            if(!GetWindowRect(hwnd,out r))throw new Exception("No such window");
            return System.Drawing.Rectangle.FromLTRB(r.Left,r.Top,r.Right,r.Bottom);
        }

        void CheckReturn()
        {
            string id=displays.First(d=>d.Screen.Primary).Id;
            var primary=System.Windows.Forms.Screen.PrimaryScreen;
            settings.For(id).Timed=false;
            SetWindowPos(handle,IntPtr.Zero,primary.WorkingArea.Left+121,primary.WorkingArea.Top+94,808,626,0x14);
            Wait(120);
            var origin=BoundsOf(handle);
            using(var child=Process.Start(new ProcessStartInfo(Process.GetCurrentProcess().MainModule.FileName,"external") {
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardInput=true
            })) {
                try {
                    var other=new IntPtr(long.Parse(child.StandardOutput.ReadLine()));
                    var initial=BoundsOf(other);
                    Options();Click("Только Сумрак");Click("EU  ·  English");Click("Save");
                    Assert(!settings.MoveAllWindows && !Settings.Read(file).MoveAllWindows,"only app selection saved across language switch");
                    Toggle(id);Wait(900);
                    Assert(BoundsOf(other)==initial && !primary.Equals(System.Windows.Forms.Screen.FromHandle(handle)),"only Sumrak moved");
                    Reveal();Wait(130);
                    Assert(BoundsOf(handle)==origin && BoundsOf(other)==initial,"only app restored");
                    Options();Click("All windows");Click("RU  ·  Русский");Click("Сохранить");
                    Assert(Settings.Read(file).MoveAllWindows,"all windows setting saved");
                    Toggle(id);Wait(200);
                    Assert(BoundsOf(other)!=initial,"other app moved");
                    Options();Click("Только Сумрак");Click("Сохранить");Wait(180);
                    Assert(BoundsOf(other)==initial && BoundsOf(handle)!=origin && curtains.Count==1,"mode change while blanked");
                    Options();Click("Все окна");Click("Сохранить");Wait(170);
                    Assert(BoundsOf(other)!=initial,"move all while blanked");
                    Minimize();Wait(100);Reveal();Wait(140);
                    Assert(!IsVisible && BoundsOf(other)==initial,"restore others from tray");
                    OpenApp();Wait(140);Assert(BoundsOf(handle)==origin,"tray reopen at original location");
                    WindowState=WindowState.Maximized;Wait(150);
                    Toggle(id);Wait(180);
                    Assert(WindowState==WindowState.Maximized && !primary.Equals(System.Windows.Forms.Screen.FromHandle(handle)),"maximized UI on other monitor");
                    Toggle(id);Wait(190);
                    Assert(WindowState==WindowState.Maximized && primary.Equals(System.Windows.Forms.Screen.FromHandle(handle)),"maximized UI back on primary");
                    WindowState=WindowState.Normal;Wait(140);
                    Assert(BoundsOf(handle)==origin,"normal frame restored after maximize");
                    settings.For(id).Timed=true;settings.For(id).Seconds=1;
                    Toggle(id);Wait(1400);
                    Assert(BoundsOf(handle)==origin && BoundsOf(other)==initial,"timer restores own and external position");
                    settings.For(id).Timed=false;
                    Toggle(id);Toggle(id);Wait(230);
                    Assert(BoundsOf(handle)==origin && BoundsOf(other)==initial,"quick double toggle returns all windows");
                    Toggle(id);Wait(180);
                    Assert(BoundsOf(other)!=initial && curtains.Count==1,"preparing exit from blackout");
                    var shades=curtains.Values.Select(c=>c.Handle).ToArray();
                    Close();Thread.Sleep(340);
                    Assert(shades.All(h=>!IsWindow(h)) && done && BoundsOf(other)==initial,"exit restores foreign window and destroys curtains");
                }
                finally {
                    if(!child.HasExited)child.StandardInput.WriteLine("quit");
                    child.WaitForExit(2000);
                }
            }
        }
        void Tests(string[] args)
        {
            bool full=args.Contains("full");
            var list=displays;
            string id=list.First().Id;
            Assert(DisplayInfo.SameLayout(list,DisplayInfo.Read()),"live display enumeration stable");
            foreach(var d in list)Console.WriteLine(d.Number+" / "+d.Model+" / "+d.Hz+" Hz");
            Console.WriteLine("window "+ActualWidth+"x"+ActualHeight+" scroll "+scroll.ScrollableHeight+" cards "+cards.ActualWidth+"x"+cards.ActualHeight);
            Snapshot("main");
            aboutButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Snapshot("license-ru");
            CheckAbout("Сумрак");
            string[] license=File.ReadAllText("LICENSE").Replace("\r\n","\n").Split(new[]{"\n---\n"},StringSplitOptions.None);
            Assert(license.Length==2 && Children<TextBlock>(backdrop).Any(t=>t.Text==license[0].Trim()),"full Russian license");
            Click("English");Snapshot("license-en");
            Assert(!English && Children<TextBlock>(backdrop).Any(t=>t.Text==license[1].Trim()),"full English license and independent language");
            Click("Русский");CloseDialog();
            GroupOptions();Snapshot("group");CloseDialog();
            Capture(id);Snapshot("capture");CloseDialog();
            ModeOptions(id);Snapshot("modes");Click("По таймеру");Snapshot("timer");CloseDialog();
            Options();Snapshot("options");var idle=Children<CheckBox>(backdrop).First();idle.IsChecked=true;idle.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));Snapshot("idle"); CloseDialog();
            Options();Click("EU  ·  English");Snapshot("preferences-en");
            Assert(English && Settings.Read(file).English && Title=="Sumrak" && tray.ContextMenuStrip.Items[3].Text=="Quit","English mode, saved and tray");
            Click("Save");Snapshot("main-en");
            About();CheckAbout("Sumrak");CloseDialog();
            Capture(id);Snapshot("capture-en");CloseDialog();
            GroupOptions();Snapshot("group-en");CloseDialog();
            ModeOptions(id);Click("Timer");Snapshot("timer-en");CloseDialog();
            Options();Click("RU  ·  Русский");Click("Сохранить");
            Assert(!English && !Settings.Read(file).English && Title=="Сумрак","Russian mode, saved");
            Width=474;displays=list.Take(1).ToArray();DrawCards();Wait(170);Snapshot("single");
            About(); Snapshot("narrow-about"); CloseDialog();
            displays=list; Width=840; DrawCards();Wait(170);
            Assert(cards.Children.Count==list.Length && list.Length>0,"display count");
            if(list.Length<=2 && ActualWidth>=800 && ActualHeight>=630) Assert(scroll.ScrollableHeight==0,"no default scroll");
            if(args.Contains("roundtrip") && displays.Length>1) { CheckReturn(); return; }
            if(!full){ Close();return; }
            Options();UpdateLayout();
            var start=Children<CheckBox>(backdrop).First(b=>(b.Content as TextBlock).Text.Contains("Windows"));
            Assert(start.IsChecked==false && !startup.Enabled,"autostart disabled by default");
            start.IsChecked=true;Click("Сохранить");
            Assert(startup.Enabled && !modal,"shortcut created in sandbox");
            Options();Click("EU  ·  English");UpdateLayout();
            start=Children<CheckBox>(backdrop).First(b=>(b.Content as TextBlock).Text.Contains("Windows"));
            Assert(start.IsChecked==true,"startup setting read from link");
            start.IsChecked=false;Click("RU  ·  Русский");Click("Сохранить");
            Assert(!startup.Enabled && !modal,"shortcut removed in sandbox");
            Identify();Assert(numbers.Count==list.Length,"identify"); HideNumbers();
            Assert(keys.Get(Shortcuts.Rescue)!=0,"emergency combination");
            int shortcut=(3<<8)+118;
            Capture(id);record(shortcut);Click("Сохранить");
            Assert(keys.Get(id)==shortcut,"global key assigned");
            Assert(!keys.Set("other",shortcut),"duplicate key denied");
            Assert(!keys.Set(id,keys.Get(Shortcuts.Rescue)) && keys.Get(id)==shortcut,"original kept on conflict");
            Assert(Settings.Read(file).For(id).Shortcut==shortcut,"saved binding");
            Snapshot("bound");
            ModeOptions(id);Click("По таймеру");Children<TextBox>(backdrop).First().Text="0";Click("Сохранить");
            Assert(modal && !settings.For(id).Timed,"refused zero timer");
            Click("Сек");Children<TextBox>(backdrop).First().Text="1";Click("Сохранить");
            Assert(settings.For(id).Seconds==1 && settings.For(id).Timed && Settings.Read(file).For(id).Seconds==1,"one second");
            int key=Enumerable.Range(100,150).Single(i=>keys.Lookup(i)==id);
            PostMessage(handle,0x312,new IntPtr(key),IntPtr.Zero);Wait(330);
            Assert(curtains.Count==1 && curtains[id].Handle!=IntPtr.Zero,"WM_HOTKEY cover");
            if(list.Length>1)Assert(!System.Windows.Forms.Screen.FromHandle(handle).Equals(list.First().Screen),"own UI moved to visible");
            Snapshot("dark");Wait(1150);Assert(curtains.Count==0,"timer restored");
            HandleKey(id);HandleKey(id);Assert(curtains.Count==0,"cancel timer by same hotkey");
            ModeOptions(id);Click("До повтора");Click("Сохранить");HandleKey(id);Wait(1200);
            Assert(session.Active.Count==1,"indefinite mode");
            HandleKey(id);Assert(session.Active.Count==0,"toggle on again");
            Capture(id);Click("Убрать клавишу"); Assert(keys.Get(id)==0,"unbind");
            const int F8=119;
            using(var foreign=new Shortcuts(handle)) {
                Assert(foreign.Set("occupied",F8),"reserve F8");
                Assert(!keys.Set(id,F8),"handles conflict with registered key");
            }
            Assert(keys.Set(id,F8),"available single key F8");
            settings.For(id).Shortcut=F8;
            Toggle(id);
            PostMessage(handle,0x7e,IntPtr.Zero,IntPtr.Zero);Wait(250);
            Assert(curtains.Count==0 && refresh,"display change clears screens immediately");
            Wait(800);
            Assert(!refresh && keys.Get(id)==F8 && displays.Length==list.Length,"hotkeys rebound after display notification");
            keys.Set(id,0);settings.For(id).Shortcut=0;
            if(displays.Length>1)
            {
                displays=list.Take(1).ToArray(); DrawCards(); Toggle(id);
                Assert(curtains.Count==1 && session.Active[id].WakeOnInput,"one-screen fallback");
                nextPoll=Now;Wait(300);
                Assert(displays.Length==list.Length && curtains.Count==0,"periodic discovery repairs missed notification");
            }
            GroupOptions();
            Toggle(Settings.Group);UpdateLayout();Assert(Children<Button>(backdrop).Any(b=>b.Content as string=="Включить выбранные"),"group action label");
            Reveal();CloseDialog();
            Toggle(Settings.Group); Assert(curtains.Count==displays.Length && session.Active.Values.All(x=>x.WakeOnInput),"fallback for all");
            HandleKey(Shortcuts.Rescue);Assert(curtains.Count==0,"rescue");
            Toggle(id);
            var curtain=curtains[id].Handle;
            PostMessage(curtain,0x203,new IntPtr(1),IntPtr.Zero);
            PostMessage(curtain,0x202,IntPtr.Zero,IntPtr.Zero);
            Wait(210);
            Assert(curtains.Count==0,"double click rescue");
            var model=new Session();
            model.Toggle(new[]{"A"},new Profile(),false,1,0);
            Assert(model.Tick(40,true,false,new string[0]) && model.Active.Count==0,"single wakes on input");
            model.Toggle(new[]{"A"},new Profile(),true,1,0);
            Assert(!model.Tick(50,true,false,new string[0]) && model.Active.Count==1,"bound ignores normal keys");
            model.Tick(100,false,true,new[]{"A","B"});
            Assert(model.Active.Count==2 && model.Active["B"].Idle && !model.Active["A"].Idle,"manual and idle coexist");
            model.Tick(130,true,false,new string[0]);Assert(model.Active.Count==1 && model.Active.ContainsKey("A"),"input only wakes idle screen");
            model.Toggle(new[]{"B"},new Profile{Timed=true,Seconds=5},false,2,0);
            Assert(!model.Tick(4999,true,false,new string[0]) && model.Tick(5000,false,false,new string[0]),"timer exact");
            Minimize(); Wait(100);Assert(!IsVisible,"minimize to tray"); OpenApp();Wait(160);Assert(IsVisible,"open from tray");
            Assert(keys.Set(Settings.Group,114),"group key registered");
            HandleKey(Settings.Group);Assert(session.Active.Count==displays.Length && session.Active.Values.All(s=>!s.WakeOnInput),"bound group activation");
            HandleKey(Settings.Group);Assert(curtains.Count==0,"bound group deactivation");
            settings.For(Settings.Group).Timed=true;settings.For(Settings.Group).Seconds=1;
            HandleKey(Settings.Group);Wait(1320);Assert(curtains.Count==0,"group timer");
            Toggle(Settings.Group);
            var handles=curtains.Values.Select(c=>c.Handle).ToArray();
            Close();Assert(curtains.Count==0 && handles.All(h=>!IsWindow(h)) && done,"close destroys all overlays");
        }
    }
}
