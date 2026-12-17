using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;

namespace Nocturne
{
    // A per-user Startup folder shortcut, only created by the Settings checkbox.
    internal sealed class StartupLink
    {
        public const string Argument="--startup";
        readonly string path;
        readonly string executable=Assembly.GetExecutingAssembly().Location;

        public StartupLink(string directory)
        {
            if(!string.IsNullOrWhiteSpace(directory))path=Path.Combine(directory,"Sumrak.lnk");
        }

        public bool Enabled
        {
            get { return File.Exists(path) && Access(false); }
        }

        public void Set(bool enabled)
        {
            if(path==null)throw new DirectoryNotFoundException();
            if(Enabled==enabled)return;
            if(enabled) {
                Access(true);
                if(!Enabled)throw new IOException();
            }
            else File.Delete(path);
        }

        bool Access(bool write)
        {
            dynamic shell=null;
            dynamic link=null;
            try
            {
                shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));
                link=shell.CreateShortcut(path);
                if(File.Exists(path) && !string.Equals((string)link.Arguments,Argument,StringComparison.Ordinal))
                    throw new IOException();
                if(write) {
                    link.TargetPath=executable;
                    link.WorkingDirectory=Path.GetDirectoryName(executable);
                    link.Arguments=Argument;
                    link.IconLocation=executable+",0";
                    link.Save();
                }
                return string.Equals((string)link.TargetPath,executable,StringComparison.OrdinalIgnoreCase);
            }
            finally {
                if(link!=null)Marshal.FinalReleaseComObject(link);
                if(shell!=null)Marshal.FinalReleaseComObject(shell);
            }
        }
    }
}