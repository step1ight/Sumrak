using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using Forms=System.Windows.Forms;
using Screen=System.Windows.Forms.Screen;

[assembly:AssemblyTitle("Сумрак")]
[assembly:AssemblyProduct("Сумрак")]
[assembly:AssemblyDescription("Затемнение мониторов, горячие клавиши и таймеры")]
[assembly:AssemblyVersion("1.1.1.0")]
[assembly:AssemblyCopyright("© 2026 step1ight")]
[assembly:System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]

namespace Nocturne
{
    static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            bool background=args.Contains(StartupLink.Argument);
            bool created;
            using(var reopen=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\Sumrak.Open.1",out created))
            {
                if(!created) {if(!background)reopen.Set();return;}
                AppWindow w=null;
                try
                {
                    var app=new Application {ShutdownMode=ShutdownMode.OnMainWindowClose};
                    w=new AppWindow(reopen, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Sumrak","settings.xml"));
                    if(background) {
                        app.MainWindow=w;
                        w.StartInTray();
                        app.Run();
                    }
                    else app.Run(w);
                }
                catch(Exception ex)
                {
                    if(w!=null) w.Cleanup();
                    MessageBox.Show(AppWindow.L("Работа остановлена. Все экраны открыты.","The app stopped. All screens are visible.")+"\n\n"+ex.Message,AppWindow.L("Сумрак","Sumrak"),MessageBoxButton.OK,MessageBoxImage.Error);
                }
                finally { if(w!=null) w.Cleanup(); }
            }
        }
    }

    internal partial class AppWindow : Window
    {
        internal static bool English;
        internal static string L(string ru,string en) { return English?en:ru; }
        static string ModelName(DisplayInfo display)
        {
            return English && display.Model=="Монитор "+display.Number ? "Monitor "+display.Number : display.Model;
        }

        readonly Stopwatch elapsed=Stopwatch.StartNew();
        long Now {get{return elapsed.ElapsedMilliseconds;}}
        readonly Session session=new Session();
        readonly Dictionary<string,Curtain> curtains=new Dictionary<string,Curtain>();
        readonly WindowMover mover=new WindowMover();
        readonly EventWaitHandle reopen;
        readonly DispatcherTimer pulse=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(150) };
        readonly string file;
        readonly Settings settings;
        readonly StartupLink startup;
        bool awaitFirstInput;
        // Kept only while our own window is away from the first screen it occupied.
        sealed class Home
        {
            public string Display;
            public System.Drawing.Rectangle Frame, WorkArea;
            public bool Maximized;
        }
        Home home;
        DisplayInfo[] displays;
        Shortcuts keys;
        Forms.NotifyIcon tray;
        System.Drawing.Icon smallIcon;
        IntPtr handle;
        bool done,refresh,awakeRequested,moveWarned;
        long refreshTime, nextPoll=3000, nextMaintenance, lastChange, hideNumbers;
        uint previousInput;
        readonly List<Window> numbers=new List<Window>();

        [StructLayout(LayoutKind.Sequential)]
        struct LastInput { public uint Size, Tick; }
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput input);
        [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint flags);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr w, IntPtr after,int x,int y,int width,int height,uint flags);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr w,out NativeRect rect);
        [StructLayout(LayoutKind.Sequential)] struct NativeRect {public int Left,Top,Right,Bottom;}
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int key, ref int val, int size);

        public AppWindow(EventWaitHandle reopen,string file,string startupFolder=null)
        {
            this.file=file;this.reopen=reopen;
            startup=new StartupLink(startupFolder??Environment.GetFolderPath(Environment.SpecialFolder.Startup));
            bool unreadable=false;
            try {settings=Settings.Read(file);} catch(Exception) {settings=new Settings();unreadable=true;}
            English=settings.English;
            displays=DisplayInfo.Read();
            PrepareProfiles();
            Build();
            if(unreadable) Notify(L("Не удалось прочитать настройки. Загружены исходные параметры.","Couldn’t read your settings. Defaults have been loaded."));
            SourceInitialized+=Initialize;
            Closed+=delegate { Cleanup(); };
        }

        public void StartInTray()
        {
            // Start with no curtains. Count idle time only after the user returns.
            awaitFirstInput=true;
            var baseline=new LastInput {Size=8};
            if(GetLastInputInfo(ref baseline))previousInput=baseline.Tick;
            new WindowInteropHelper(this).EnsureHandle();
        }

        void PrepareProfiles()
        {
            bool fresh=settings.Profiles.Count==0;
            foreach(var d in displays) {
                if(fresh)settings.Members.Add(d.Id);
                settings.For(d.Id);
            }
            settings.For(Settings.Group);
        }

        void Initialize(object sender,EventArgs args)
        {
            handle=new WindowInteropHelper(this).Handle;
            HwndSource.FromHwnd(handle).AddHook(Messages);
            int yes=1,rounded=2; DwmSetWindowAttribute(handle,20,ref yes,4);DwmSetWindowAttribute(handle,33,ref rounded,4);
            keys=new Shortcuts(handle);
            Bind(); DrawCards();
            InitTray();
            ApplyPower();
            pulse.Tick+=OnTick; pulse.Start(); lastChange=Now;
        }

        void Bind()
        {
            keys.Dispose();
            foreach(int f in new[]{10,11,9,8,7}) if(keys.Set(Shortcuts.Rescue,(3<<8)+111+f))break;
            if(keys.Get(Shortcuts.Rescue)==0)Notify(L("Сочетание возврата занято. Дважды щёлкни по чёрному экрану для возврата.","The restore shortcut is unavailable. Double-click a black screen to restore all monitors."));
            foreach(var id in displays.Select(d=>d.Id).Concat(new[]{Settings.Group}))
                if(Targets(id).Length>0 && !keys.Set(id,settings.For(id).Shortcut))
                    Notify(L("Клавиша для «","The shortcut for “")+NameOf(id)+L("» занята. Выбери другую.","” is in use. Choose another."));
        }

        void InitTray()
        {
            var menu=new Forms.ContextMenuStrip();
            menu.Items.Add("",null,delegate{OpenApp();});
            menu.Items.Add("",null,delegate{Reveal();});
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("",null,delegate{Close();});
            using(var s=Resource("appicon")) smallIcon=new System.Drawing.Icon(s,32,32);
            tray=new Forms.NotifyIcon {Icon=smallIcon, ContextMenuStrip=menu, Visible=true};
            TrayLanguage();
            tray.MouseClick+=delegate(object o, Forms.MouseEventArgs e) {if(e.Button==Forms.MouseButtons.Left)OpenApp();};
        }

        void TrayLanguage()
        {
            tray.Text=L("Сумрак","Sumrak");
            var menu=tray.ContextMenuStrip.Items;
            menu[0].Text=L("Открыть «Сумрак»","Open Sumrak");
            menu[1].Text=L("Вернуть все экраны","Restore all monitors");
            menu[3].Text=L("Выйти","Quit");
        }
        void OpenApp()
        {
            if(session.Active.Count>=displays.Length) Reveal();
            Show(); if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
            MoveOwnWindow(Lit());Activate();
        }

        IntPtr Messages(IntPtr hwnd,int message,IntPtr w,IntPtr l,ref bool handled)
        {
            if(done)return IntPtr.Zero;
            if(message==0x312) {
                handled=true;
                string id=keys.Lookup(w.ToInt32());
                if(id!=null) Dispatcher.BeginInvoke(new Action(delegate{HandleKey(id);}));
            }
            if(message==0x7e || (message==0x218 && (w.ToInt32()==4||w.ToInt32()==7||w.ToInt32()==18)))
            {
                refresh=true;refreshTime=Now+700;
                Dispatcher.BeginInvoke(new Action(delegate{
                    if(done)return;
                    CloseDialog();
                    // A disconnected screen must not receive its old windows.
                    if(curtains.Count>0) {
                        var before=displays;
                        displays=DisplayInfo.Read();
                        try {Reveal();}
                        finally {displays=before;}
                    }
                }));
            }
            return IntPtr.Zero;
        }

        void HandleKey(string id)
        {
            if(done)return;
            int code=keys.Get(id);
            if(id==Shortcuts.Rescue) {
                if(record!=null && IsActive && curtains.Count==0)record(code);
                else Reveal();
                return;
            }
            if(IsActive && curtains.Count<displays.Length) {
                if(record!=null) {record(code);return;}
                var box=System.Windows.Input.Keyboard.FocusedElement as TextBox;
                if(box!=null && ((code>=48 && code<=57)||(code>=96 && code<=105))) {
                    int caret=box.SelectionStart;
                    if(box.Text.Length-box.SelectionLength<box.MaxLength) {
                        box.SelectedText=(code-(code>=96?96:48)).ToString();
                        box.Select(caret+1,0);
                    }
                    return;
                }
            }
            Toggle(id);
        }

        string NameOf(string id) {return id==Settings.Group?L("Группа","Group"):ModelName(displays.First(d=>d.Id==id));}
        string[] Targets(string id)
        {
            return displays.Where(d=>id==Settings.Group?settings.Members.Contains(d.Id):d.Id==id).Select(d=>d.Id).ToArray();
        }
        void Toggle(string id)
        {
            if(refresh || done) return;
            string[] ids=Targets(id);
            if(ids.Length==0) {Notify(L("Сначала выбери мониторы.","Select monitors first."));return;}
            session.Toggle(ids,settings.For(id),keys.Get(id)!=0,displays.Length,Now);
            Sync();
        }
        void Reveal()
        {
            session.Active.Clear();Sync();
        }
        void ClearCurtains()
        {
            foreach(var c in curtains.Values) c.Dispose();
            curtains.Clear();
        }

        Screen[] Lit() {return displays.Where(d=>!session.Active.ContainsKey(d.Id)).Select(d=>d.Screen).ToArray();}
        void MoveOwnWindow(Screen[] lit)
        {
            if(lit.Length==0 || !IsVisible || WindowState==WindowState.Minimized)return;
            if(home!=null) {
                var original=displays.FirstOrDefault(d=>d.Id==home.Display);
                if(original==null)home=null;
                else if(lit.Contains(original.Screen)) {
                    var frame=home.Frame;
                    if(home.WorkArea!=original.Screen.WorkingArea)
                        frame=WindowMover.Fit(frame,home.WorkArea,original.Screen.WorkingArea,true);
                    if(WindowState==WindowState.Maximized)WindowState=WindowState.Normal;
                    bool maximize=home.Maximized;
                    home=null;
                    SetWindowPos(handle,IntPtr.Zero,frame.Left,frame.Top,frame.Width,frame.Height,0x14);
                    if(maximize)WindowState=WindowState.Maximized;
                    return;
                }
            }

            var source=Screen.FromHandle(handle);
            if(lit.Contains(source))return;
            var from=displays.FirstOrDefault(d=>d.Screen.Equals(source));
            if(from==null)return;
            bool wasMaximized=WindowState==WindowState.Maximized;
            if(wasMaximized)WindowState=WindowState.Normal;
            try {
                NativeRect r; if(!GetWindowRect(handle,out r))return;
                var rect=System.Drawing.Rectangle.FromLTRB(r.Left,r.Top,r.Right,r.Bottom);
                var dest=lit.OrderByDescending(s=>s.Primary).First().WorkingArea;
                int width=Math.Min(rect.Width,dest.Width),height=Math.Min(rect.Height,dest.Height);
                bool moved=SetWindowPos(handle,IntPtr.Zero,dest.Left+(dest.Width-width)/2,
                    dest.Top+(dest.Height-height)/2,width,height,0x14);
                if(moved && home==null)home=new Home{Display=from.Id,Frame=rect,
                    WorkArea=source.WorkingArea,Maximized=wasMaximized};
            }
            finally { if(wasMaximized) WindowState=WindowState.Maximized; }
        }

        void Relocate()
        {
            var lit=Lit();
            var dark=displays.Where(d=>session.Active.ContainsKey(d.Id)).Select(d=>d.Screen).ToArray();
            MoveOwnWindow(lit);
            int refused=settings.MoveAllWindows ? mover.MoveOff(dark,lit)
                : mover.MoveOff(new Screen[0],displays.Select(d=>d.Screen).ToArray());
            if(refused>0 && !moveWarned) {
                moveWarned=true;Notify(L("Не все окна удалось перенести. Некоторые программы управляют своим положением сами.","Some windows could not be moved. Certain apps control their own position."));
            }
            if(dark.Length==0)moveWarned=false;
        }
        void Sync()
        {
            lastChange=Now; HideNumbers();
            var baseline=new LastInput {Size=8};
            if(GetLastInputInfo(ref baseline))previousInput=baseline.Tick;
            try {
                foreach(string id in curtains.Keys.Where(k=>!session.Active.ContainsKey(k)).ToArray())
                {
                    curtains[id].Dispose();curtains.Remove(id);
                }
                foreach(var d in displays.Where(s=>session.Active.ContainsKey(s.Id) && !curtains.ContainsKey(s.Id))) {
                    var shade = new Curtain(Reveal);curtains.Add(d.Id,shade);
                    shade.Cover(d.Screen.Bounds);
                }
                Relocate(); nextMaintenance=Now+750;
            }
            catch(Exception) { FailOpen(); }
            DrawCards();
            if(refreshGroup!=null)refreshGroup();
        }
        void FailOpen()
        {
            ClearCurtains();session.Active.Clear();
            RestoreAfterStop();
            Notify(L("Не удалось затемнить монитор. Изображение возвращено.","Couldn’t blank the monitor. All screens have been restored."));
        }

        void ScanDisplays()
        {
            bool notified=refresh;
            refresh=false;
            nextPoll=Now+3000;
            var fresh=DisplayInfo.Read();
            if(!notified && DisplayInfo.SameLayout(displays,fresh))return;
            CloseDialog();HideNumbers();
            int oldCount=displays.Length;
            displays=fresh;
            if(curtains.Count>0 || home!=null)Reveal();
            if(WindowState==WindowState.Normal) {
                if(oldCount==1 && fresh.Length>1 && Math.Abs(Width-506)<2)
                    Width=Math.Min(840,SystemParameters.WorkArea.Width-16);
                if(oldCount>1 && fresh.Length==1 && Math.Abs(Width-840)<2)
                    Width=Math.Min(506,SystemParameters.WorkArea.Width-16);
            }
            PrepareProfiles();Bind();DrawCards();lastChange=Now;
        }

        void OnTick(object sender,EventArgs e)
        {
            if(done) return;
            if(reopen!=null && reopen.WaitOne(0))OpenApp();
            long now=Now;
            if(now>toastUntil)toast.Visibility=Visibility.Collapsed;
            if(numbers.Count>0 && now>=hideNumbers)HideNumbers();
            if(refresh && now<refreshTime)return;
            if(refresh || now>=nextPoll)ScanDisplays();
            var input=new LastInput {Size=8};
            bool good=GetLastInputInfo(ref input);
            bool activity=good && previousInput!=input.Tick;
            previousInput=input.Tick;
            if(awaitFirstInput && activity) { awaitFirstInput=false;lastChange=now; }
            uint idleMilliseconds=unchecked((uint)Environment.TickCount-input.Tick);
            long threshold=settings.IdleSeconds*1000L;
            bool idleDue=!awaitFirstInput && good && settings.Idle && now-lastChange>=threshold && idleMilliseconds>=threshold &&
                backdrop.Visibility!=Visibility.Visible && numbers.Count==0;
            if(!good && session.Active.Values.Any(s=>s.WakeOnInput || s.Idle)) {Reveal(); return;}
            if (session.Tick(now,activity,idleDue,
                displays.Where(d=>settings.IdleTargets.Contains(d.Id)).Select(d=>d.Id))) Sync();
            if(curtains.Count==0)return;
            UpdateTimes();
            if(now<nextMaintenance)return;
            nextMaintenance=now+750;
            try {
                foreach(var c in curtains.Values)c.Maintain();
                Relocate();
            }
            catch(Exception) {FailOpen();DrawCards();}
        }

        void ApplyPower()
        {
            if(awakeRequested==settings.Awake)return;
            if(SetThreadExecutionState(settings.Awake?0x80000003u:0x80000000u)==0)
            {
                settings.Awake=awakeRequested;Notify(L("Windows не приняла настройку спящего режима.","Windows couldn’t apply the sleep setting."));return;
            }
            awakeRequested=settings.Awake;
        }
        void Save()
        {
            lastChange=Now;
            try {settings.Write(file);}
            catch(Exception) {Notify(L("Не удалось сохранить настройки. Изменения действуют до выхода.","Couldn’t save settings. Changes will last until you quit."));}
            DrawCards();
        }

        void Identify()
        {
            HideNumbers();
            foreach(var d in displays.Where(d=>!session.Active.ContainsKey(d.Id))) {
                var n=Txt(d.Number.ToString(),52,White,true); n.HorizontalAlignment=HorizontalAlignment.Center;
                var label=Txt(ModelName(d),14,Lavender,true);label.HorizontalAlignment=HorizontalAlignment.Center;
                var stack=new StackPanel {VerticalAlignment=VerticalAlignment.Center};
                stack.Children.Add(n);stack.Children.Add(label);
                var pop=new Window {WindowStyle=WindowStyle.None,ShowActivated=false,ShowInTaskbar=false,ResizeMode=ResizeMode.NoResize,
                    Background=B(Base),Width=184,Height=126,Topmost=true,Content=Box(stack,Card,0,Edge),Focusable=false};
                numbers.Add(pop);pop.Show();
                IntPtr h=new WindowInteropHelper(pop).Handle;
                var b=d.Screen.Bounds;NativeRect rect; GetWindowRect(h,out rect);
                SetWindowPos(h,new IntPtr(-1),b.Left+(b.Width-rect.Right+rect.Left)/2,b.Top+(b.Height-rect.Bottom+rect.Top)/2,0,0,0x11);
            }
            hideNumbers=Now+2150;
        }
        void HideNumbers()
        {
            foreach(var n in numbers) n.Close();
            numbers.Clear();
        }
        void RestoreAfterStop()
        {
            try {
                if(!done)MoveOwnWindow(Lit());
                var connected=DisplayInfo.Read().Select(d=>d.Screen).ToArray();
                mover.MoveOff(new Screen[0],connected);
            }
            catch(Exception ex) { Debug.WriteLine(ex); }
        }
        public void Cleanup()
        {
            if(done)return;
            done=true;pulse.Stop();ClearCurtains();HideNumbers();
            RestoreAfterStop();
            if(awakeRequested) SetThreadExecutionState(0x80000000u);
            if(keys!=null)keys.Dispose();
            if(tray!=null) { tray.Visible=false;tray.ContextMenuStrip.Dispose();tray.Dispose(); }
            if(smallIcon!=null) smallIcon.Dispose();
        }
    }
}
