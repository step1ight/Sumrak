using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Runtime.InteropServices;

static class Isolated
{
    [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
    struct Startup
    {
        public int Size;
        public string Reserved, Desktop, Title;
        public uint X,Y,W,H,Columns,Rows,Fill,Flags;
        public short Show, ReservedSize;
        public IntPtr ReservedPtr, Input, Output, Error;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Handles { public IntPtr Process, Thread; public uint Pid, Tid; }

    [DllImport("user32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
    static extern IntPtr CreateDesktop(string name, IntPtr dev, IntPtr mode, int flags, uint access, IntPtr sa);
    [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr desktop);
    [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
    static extern bool CreateProcess(string exe, StringBuilder commandLine, IntPtr processAttributes, IntPtr threadAttributes,
        bool inherit, uint flags, IntPtr environment, string directory, ref Startup startup, out Handles handles);
    [DllImport("kernel32.dll", SetLastError=true)] static extern uint WaitForSingleObject(IntPtr handle,uint ms);
    [DllImport("kernel32.dll", SetLastError=true)] static extern bool GetExitCodeProcess(IntPtr handle, out int code);
    [DllImport("kernel32.dll", SetLastError=true)] static extern bool TerminateProcess(IntPtr handle, int code);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
    [DllImport("kernel32.dll")] static extern IntPtr GetStdHandle(int channel);
    [DllImport("kernel32.dll")] static extern bool DuplicateHandle(IntPtr source,IntPtr from,IntPtr target,out IntPtr to,uint access,bool inherit,int options);
    static IntPtr Copy(int channel)
    {
        var self=GetCurrentProcess();
        IntPtr result;
        return DuplicateHandle(self,GetStdHandle(channel),self,out result,0,true,2) ? result : IntPtr.Zero;
    }
    static string Quote(string arg)
    {
        var sb=new StringBuilder().Append('"');
        int slashes=0;
        foreach(char c in arg)
        {
            if(c=='\\'){slashes++;continue;}
            sb.Append('\\',c=='"' ? slashes*2+1 : slashes);
            sb.Append(c);
            slashes=0;
        }
        return sb.Append('\\',slashes*2).Append('"').ToString();
    }
    static int Main(string[] args)
    {
        uint seconds;
        if (args.Length<2 || !uint.TryParse(args[0],out seconds) || seconds==0 || seconds>86400)
        {
            Console.Error.WriteLine("Usage: Isolated.exe timeout_in_seconds path_to_program.exe [args...]");
            return 125;
        }
        var startup=new Startup{Size=Marshal.SizeOf(typeof(Startup)),Desktop="SumrakTest"+Guid.NewGuid().ToString("N")};
        var handles=new Handles();
        IntPtr desktop=IntPtr.Zero;
        try
        {
            var path=Path.GetFullPath(args[1]);
            if(!File.Exists(path)) throw new FileNotFoundException(path);
            desktop=CreateDesktop(startup.Desktop,IntPtr.Zero,IntPtr.Zero,0,0x1FF,IntPtr.Zero);
            if(desktop==IntPtr.Zero) throw new Win32Exception();
            var command=new StringBuilder(Quote(path));
            foreach(string arg in args.Skip(2))command.Append(' ').Append(Quote(arg));
            startup.Input=Copy(-10);
            startup.Output=Copy(-11);
            startup.Error=Copy(-12);
            if(startup.Output!=IntPtr.Zero && startup.Error!=IntPtr.Zero)startup.Flags=0x100;
            if(!CreateProcess(path,command,IntPtr.Zero,IntPtr.Zero,startup.Flags!=0,0x08000000,IntPtr.Zero,
                    Environment.CurrentDirectory,ref startup,out handles)) throw new Win32Exception();
            uint wait=WaitForSingleObject(handles.Process,seconds*1000);
            if(wait==258)
            {
                if(!TerminateProcess(handles.Process,124)) throw new Win32Exception();
                WaitForSingleObject(handles.Process,3000);
                Console.Error.WriteLine("Child timeout after "+seconds+" s");
                return 124;
            }
            if(wait!=0) throw new Win32Exception();
            int code;
            if(!GetExitCodeProcess(handles.Process,out code)) throw new Win32Exception();
            return code;
        }
        catch(Exception ex){ Console.Error.WriteLine(ex.Message);return 125; }
        finally
        {
            foreach(IntPtr h in new[]{handles.Thread,handles.Process,startup.Input,startup.Output,startup.Error})
                if(h!=IntPtr.Zero)CloseHandle(h);
            if(desktop!=IntPtr.Zero)CloseDesktop(desktop);
        }
    }
}
