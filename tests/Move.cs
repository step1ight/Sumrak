using System;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Threading;
using System.Linq;
using System.Text;
using Nocturne;

internal static class Test
{
    [DllImport("user32", CharSet=CharSet.Unicode, SetLastError=true)] static extern IntPtr CreateDesktop(string name, IntPtr dev, IntPtr mode, int flags, uint access, IntPtr sa);
    [DllImport("user32", CharSet=CharSet.Unicode, SetLastError=true)] static extern IntPtr OpenDesktop(string name, uint flags, bool inherit, uint access);
    [DllImport("user32", SetLastError=true)] static extern bool SetThreadDesktop(IntPtr desktop);
    [DllImport("user32", SetLastError=true)] static extern bool CloseDesktop(IntPtr desktop);
    [DllImport("user32")] static extern bool SetProcessDpiAwarenessContext(IntPtr context);
    [DllImport("user32")] static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32")] static extern bool IsZoomed(IntPtr hwnd);
    [DllImport("user32")] static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32")] static extern bool ShowWindow(IntPtr hwnd, int cmd);
    [DllImport("user32")] static extern bool GetWindowRect(IntPtr hwnd, out R rect);
    [DllImport("user32")] static extern bool GetWindowPlacement(IntPtr hwnd, ref WP rect);
    [DllImport("user32")] static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x,int y,int w,int h,int flags);
    [DllImport("user32")] static extern IntPtr GetActiveWindow();
    [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("user32")] static extern IntPtr GetThreadDesktop(uint id);
    [DllImport("kernel32")] static extern uint GetCurrentThreadId();
    [DllImport("user32", CharSet=CharSet.Unicode)] static extern bool GetUserObjectInformation(IntPtr obj,int index,StringBuilder name,int len,out int needed);
    [DllImport("user32",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd,StringBuilder sb,int len);
    [DllImport("user32")] static extern bool EnumWindows(EnumProc proc, IntPtr state);
    delegate bool EnumProc(IntPtr hwnd, IntPtr state);
    [StructLayout(LayoutKind.Sequential)] struct R { public int l,t,r,b; }
    [StructLayout(LayoutKind.Sequential)] struct WP { public int Length, Flags, Show; public Point Min, Max; public R Normal; }
    static WP Placement(IntPtr hwnd) { var p=new WP{Length=44};if(!GetWindowPlacement(hwnd,ref p)) throw new Exception("placement");return p; }
    static Rectangle Bounds(IntPtr hwnd) { R rect;GetWindowRect(hwnd,out rect);return Rectangle.FromLTRB(rect.l,rect.t,rect.r,rect.b); }
    static Screen source, target;
    static string name;
    static string CurrentDesktop()
    {
        var b = new StringBuilder(260);
        int needed;
        if (!GetUserObjectInformation(GetThreadDesktop(GetCurrentThreadId()),2,b,520,out needed)) throw new Exception("desktop name unavailable");
        return b.ToString();
    }
    static void Assert(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
        Console.Error.WriteLine("PASS " + message);
    }
    static Form Create(Screen display, string title)
    {
        Rectangle b = display.WorkingArea;
        return new Form { StartPosition = FormStartPosition.Manual, Bounds = new Rectangle(b.Left+40,b.Top+80,760,560), Text = title };
    }
    static void Child()
    {
        var forms = Enumerable.Range(0,9).Select(i=>Create(i==5?target:source,"test "+i)).ToArray();
        forms[4].FormBorderStyle=FormBorderStyle.FixedDialog;
        forms[3].Bounds=source.Bounds;
        forms[3].FormBorderStyle=FormBorderStyle.None;
        forms[8].Bounds=Rectangle.Inflate(source.WorkingArea,-10,-10);
        foreach(var f in forms) f.Show();
        ShowWindow(forms[1].Handle,3);
        ShowWindow(forms[2].Handle,2);
        ShowWindow(forms[7].Handle,3);
        ShowWindow(forms[7].Handle,2);
        forms[6].Hide();
        forms[5].Activate();
        Application.DoEvents();
        var active=GetActiveWindow();
        Console.WriteLine(string.Join(",",forms.Select(f=>f.Handle.ToString())));
        Console.Out.Flush();
        var elapsed=Stopwatch.StartNew();
        while(elapsed.ElapsedMilliseconds < 18000) {
            var read=System.Threading.Tasks.Task.Run(()=>Console.ReadLine());
            while(!read.IsCompleted && elapsed.ElapsedMilliseconds < 18000){Thread.Sleep(10);Application.DoEvents();}
            if(!read.IsCompleted || read.Result==null || read.Result=="quit")break;
            if(read.Result=="hold") {
                Console.WriteLine("held"); Console.Out.Flush();
                if(Console.ReadLine()!="resume")break;
            }
            if(read.Result=="close") {
                forms[4].Close();
                Console.WriteLine("closed"); Console.Out.Flush();
            }
            if(read.Result=="minimize") {
                ShowWindow(forms[0].Handle,7);
                Console.WriteLine("minimized"); Console.Out.Flush();
            }
        }
        Console.WriteLine(active==GetActiveWindow() ? "focusOK" : "focusChanged");
        foreach(var f in forms) f.Dispose();
    }
    static void Returned(IntPtr[] handles, Rectangle[] before, WP[] original, string label)
    {
        Thread.Sleep(250);
        for(int i=0;i<handles.Length;i++) {
            var wp=Placement(handles[i]);
            if(!wp.Normal.Equals(original[i].Normal) || wp.Show!=original[i].Show ||
                (wp.Flags & 2)!=(original[i].Flags & 2) || Bounds(handles[i])!=before[i]) {
                Console.Error.WriteLine("window "+i+" before "+before[i]+" now "+Bounds(handles[i])+
                    " normal "+ original[i].Normal.l+","+original[i].Normal.t+" -> "+wp.Normal.l+","+wp.Normal.t+
                    " show "+original[i].Show+" -> "+wp.Show+" flags "+original[i].Flags+" -> "+wp.Flags);
                throw new Exception(label+" restore mismatch");
            }
        }
        Assert(true,label+": all positions, sizes, normal rectangles and show states restored");
    }
    static void Check()
    {
        var exe=Process.GetCurrentProcess().MainModule.FileName;
        using(var child=Process.Start(new ProcessStartInfo(exe,name+" "+source.Primary) {UseShellExecute=false, CreateNoWindow=true, RedirectStandardOutput=true, RedirectStandardInput=true}))
        using(var own=Create(source,"own"))
        {
            try
            {
                var received=child.StandardOutput.ReadLineAsync();
                Assert(received.Wait(12000) && received.Result!=null,"child ready");
                var handles=received.Result.Split(',').Select(h=>new IntPtr(long.Parse(h))).ToArray();
                var before=handles.Select(Bounds).ToArray();
                var original=handles.Select(Placement).ToArray();
                own.Show();
                var origin=own.Bounds;
                var mover=new WindowMover();
                Screen[] dark={source},lit={target};
                Assert(CurrentDesktop()==name, "isolated desktop");
                int seen =0;
                bool safe = true;
                EnumWindows(delegate(IntPtr hwnd,IntPtr unused){
                    uint pid;GetWindowThreadProcessId(hwnd,out pid);
                    if (handles.Contains(hwnd)) seen++;
                    if (!handles.Contains(hwnd) && pid!=Process.GetCurrentProcess().Id && IsWindowVisible(hwnd)) {var sb=new StringBuilder(200);GetClassName(hwnd,sb,200);if(sb.ToString()!="UAC_InputIndicatorOverlayWnd" && sb.ToString()!="UAC Input Indicator"){safe=false; Console.Error.WriteLine("Unexpected desktop window: "+sb);}}
                    return true;
                },IntPtr.Zero);
                Console.Error.WriteLine("seen "+seen);Assert(safe && seen==handles.Length,"desktop contains only test windows");
                Assert(mover.MoveOff(dark,new Screen[0])==0 && Bounds(handles[0])==before[0],"no lit display means no movement");
                var elapsed=Stopwatch.StartNew();
                int failed=mover.MoveOff(dark,lit);
                Console.Error.WriteLine("elapsed "+elapsed.ElapsedMilliseconds+" ms, rejected "+failed);
                Thread.Sleep(500);
                Application.DoEvents();
                for(int i=0;i<handles.Length;i++)
                {
                    var h=handles[i];
                    Console.Error.WriteLine(i+" "+before[i]+" -> "+Bounds(h)+" "+Screen.FromHandle(h).DeviceName+" maximized="+IsZoomed(h)+" minimized="+IsIconic(h));
                }
                Assert(failed==0,"no rejected move");
                Assert(own.Bounds==origin,"own untouched");
                Assert(target.WorkingArea.Contains(Bounds(handles[0])),"normal moved");
                Assert(Screen.FromHandle(handles[1]).Equals(target) && IsZoomed(handles[1]),"maximized moved, still maximized");
                Assert(Screen.FromHandle(handles[2]).Equals(target) && IsIconic(handles[2]),"minimized restored position moved");
                Assert(Bounds(handles[3])==target.Bounds,"fullscreen moved");
                Assert(target.WorkingArea.Contains(Bounds(handles[4])) && Bounds(handles[4]).Size==before[4].Size,"fixed size moved");
                Assert(Bounds(handles[5])==before[5],"lit untouched");
                Assert(Bounds(handles[6])==before[6] && !IsWindowVisible(handles[6]),"hidden untouched");
                Assert(Screen.FromHandle(handles[7]).Equals(target) && IsIconic(handles[7]),"minimized from maximized");
                Assert(mover.MoveOff(dark,lit)==0,"repeat no errors");
                Screen[] all={source,target},none={};
                Assert(mover.MoveOff(all,none)==0,"no lit screens retain original data");
                Assert(mover.MoveOff(none,all)==0,"return everyone");
                Returned(handles,before,original,"full return");

                child.StandardInput.WriteLine("hold");
                Assert(child.StandardOutput.ReadLine()=="held","blocked test window queue");
                elapsed.Restart();
                Assert(mover.MoveOff(dark,lit)==0,"rapid move queued");
                Assert(mover.MoveOff(none,all)==0,"rapid return queued");
                Assert(elapsed.ElapsedMilliseconds<400,"no UI thread wait");
                child.StandardInput.WriteLine("resume");
                Returned(handles,before,original,"rapid return");

                Assert(mover.MoveOff(dark,lit)==0,"repeated movement");
                Thread.Sleep(180);
                Assert(SetWindowPos(handles[0],IntPtr.Zero,source.Bounds.Left+250,source.Bounds.Top+120,600,500,0x4214),"simulate window changing position");
                Thread.Sleep(180);
                Assert(mover.MoveOff(dark,lit)==0,"second move");
                Thread.Sleep(180);
                Assert(Screen.FromHandle(handles[0]).Equals(target),"second move applied");
                Assert(mover.MoveOff(lit,dark)==0,"partial return");
                Thread.Sleep(200);
                Assert(Bounds(handles[0])==before[0] && Screen.FromHandle(handles[5]).Equals(source),"first origin saved, newly dark display evacuated");
                Assert(mover.MoveOff(none,all)==0,"remaining display restored");
                Returned(handles,before,original,"partial return");

                Assert(mover.MoveOff(dark,lit)==0,"move before manual minimize");
                Thread.Sleep(160);
                child.StandardInput.WriteLine("minimize");
                Assert(child.StandardOutput.ReadLine()=="minimized","user minimized test window");
                Assert(mover.MoveOff(none,all)==0,"return after manual minimize");
                Thread.Sleep(160);
                Assert(IsIconic(handles[0]) && Placement(handles[0]).Normal.Equals(original[0].Normal),
                    "manual minimize preserved with correct original position");

                Assert(mover.MoveOff(dark,lit)==0,"test removal of monitor");
                Thread.Sleep(160);
                child.StandardInput.WriteLine("close");
                Assert(child.StandardOutput.ReadLine()=="closed","removed one moved window");
                Assert(mover.MoveOff(none,lit)==0 && mover.MoveOff(none,all)==0,"missing display no stale actions");
                Thread.Sleep(160);
                Assert(Screen.FromHandle(handles[0]).Equals(target),"disconnected display discarded");
                Assert(mover.MoveOff(lit,dark)==0,"new history");
                Thread.Sleep(160);
                Assert(mover.MoveOff(none,none)==0 && mover.MoveOff(none,all)==0,"reset history");
                Thread.Sleep(160);
                Assert(Screen.FromHandle(handles[0]).Equals(source),"reset discarded history");
                child.StandardInput.WriteLine("quit");
                Assert(child.StandardOutput.ReadLine()=="focusOK","active unchanged");
            }
            finally
            {
                if(!child.HasExited) child.StandardInput.WriteLine("quit");
                child.WaitForExit(3000);
            }
        }
    }
    public static int Main(string[] args)
    {
        SetProcessDpiAwarenessContext(new IntPtr(-4));
        bool parent=args.Length==0;
        name=parent ? "NocturneTest"+Guid.NewGuid().ToString("N"):args[0];
        if(!name.StartsWith("NocturneTest") || name.Length!=44) throw new Exception("not a test desktop");
        var desk=parent?CreateDesktop(name,IntPtr.Zero,IntPtr.Zero,0,0x1FF,IntPtr.Zero):OpenDesktop(name,0,false,0x1FF);
        if(desk==IntPtr.Zero) throw new System.ComponentModel.Win32Exception();
        Exception failure=null;
        var thread=new Thread(delegate(){
            try
            {
                if(!SetThreadDesktop(desk)) throw new System.ComponentModel.Win32Exception();
                if(CurrentDesktop()!=name) throw new Exception("wrong desktop");
                if(parent)
                {
                    var darkArea=new Rectangle(-2200,-1000,2048,1100);
                    var lightArea=new Rectangle(200,45,1080,940);
                    Assert(WindowMover.Fit(new Rectangle(-1970,-950,1850,1090),darkArea,lightArea,true)==lightArea,"resizable capped");
                    Assert(WindowMover.Fit(new Rectangle(-2100,-980,1400,940),darkArea,lightArea,false)==new Rectangle(200,45,1400,940),"fixed size top left");
                    Assert(WindowMover.Fit(new Rectangle(-852,-200,700,300),darkArea,lightArea,true)==new Rectangle(580,685,700,300),"bottom right preserved");
                    source=Screen.AllScreens.First(s=>!s.Primary);
                    target=Screen.PrimaryScreen;
                    Check();
                    var temp=source;source=target;target=temp;
                    Check();
                }
                else
                {
                    source=Screen.AllScreens.First(s=>s.Primary==bool.Parse(args[1]));
                    target=Screen.AllScreens.First(s=>s.Primary!=source.Primary);
                    Child();
                }
            }
            catch(Exception e){failure=e;}
        });
        thread.Start();thread.Join();
        CloseDesktop(desk);
        if(failure!=null){Console.Error.WriteLine(failure);return 1;}
        return 0;
    }
}
