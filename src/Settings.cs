using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;

namespace Nocturne
{
    internal sealed class Profile
    {
        public int Shortcut;
        public bool Timed;
        public int Seconds = 300;
    }

    internal sealed class Settings
    {
        public const string Group = "group";
        public bool Awake, Idle;
        public bool MoveAllWindows = true;
        public bool English = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName!="ru";
        public int IdleSeconds = 300;
        public readonly HashSet<string> Members = new HashSet<string>();
        public readonly HashSet<string> IdleTargets = new HashSet<string>();
        public readonly Dictionary<string,Profile> Profiles = new Dictionary<string,Profile>();

        public Profile For(string id)
        {
            Profile p;
            if (!Profiles.TryGetValue(id, out p))
                p = Profiles[id] = new Profile();
            return p;
        }

        static int Duration(XElement e)
        {
            return Math.Max(1, Math.Min(86400, (int?)e.Attribute("seconds") ?? 300));
        }

        public static Settings Read(string file)
        {
            var s = new Settings();
            if (!File.Exists(file)) return s;
            var data = XElement.Load(file);
            s.English = (bool?)data.Attribute("english") ?? s.English;
            s.Idle = (bool?)data.Attribute("idle") ?? false;
            s.Awake = (bool?)data.Attribute("awake") ?? false;
            s.MoveAllWindows = (bool?)data.Attribute("moveAllWindows") ?? true;
            s.IdleSeconds = Duration(data);
            foreach(var node in data.Elements("display"))
            {
                string id = (string)node.Attribute("id");
                if(string.IsNullOrWhiteSpace(id)) continue;
                s.Profiles[id] = new Profile {
                    Shortcut = (int?)node.Attribute("key") ?? 0,
                    Timed = (bool?)node.Attribute("timed") ?? false,
                    Seconds = Duration(node)
                };
                if((bool?)node.Attribute("member") == true) s.Members.Add(id);
                if((bool?)node.Attribute("idle") == true) s.IdleTargets.Add(id);
            }
            return s;
        }

        public void Write(string file)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            var data = new XElement("settings", new XAttribute("english",English),new XAttribute("idle",Idle),new XAttribute("awake",Awake),
                new XAttribute("moveAllWindows",MoveAllWindows), new XAttribute("seconds",IdleSeconds), Profiles.Select(pair =>
                new XElement("display",new XAttribute("id",pair.Key), new XAttribute("key",pair.Value.Shortcut),
                new XAttribute("timed",pair.Value.Timed),new XAttribute("seconds",pair.Value.Seconds),
                new XAttribute("member", Members.Contains(pair.Key)), new XAttribute("idle",IdleTargets.Contains(pair.Key)))));
            data.Save(file + ".new");
            if (File.Exists(file)) File.Replace(file + ".new",file,null);
            else File.Move(file + ".new",file);
        }
    }

    internal sealed class Shade
    {
        public long Until;
        public bool Idle, WakeOnInput;
    }

    // Each activation takes a snapshot. Editing a duration only affects the next start.
    internal sealed class Session
    {
        public readonly Dictionary<string,Shade> Active = new Dictionary<string,Shade>();
        public bool AllDark(string[] ids)
        {
            return ids.Length > 0 && ids.All(Active.ContainsKey);
        }

        public void Toggle(string[] ids, Profile profile, bool registered, int connected, long now)
        {
            if (AllDark(ids))
            {
                foreach (string id in ids) Active.Remove(id);
                return;
            }
            bool last = Active.Keys.Union(ids).Count() >= connected;
            foreach (string id in ids)
                Active[id] = new Shade {
                    Until = profile.Timed ? now + profile.Seconds * 1000L : 0,
                    WakeOnInput = last && !profile.Timed && !registered
                };
        }

        public bool Tick(long now, bool input, bool idleDue, IEnumerable<string> idleTargets)
        {
            bool changed = false;
            foreach (var pair in Active.ToArray())
            {
                Shade s = pair.Value;
                if ((s.Until > 0 && now >= s.Until) || (input && (s.Idle || s.WakeOnInput)))
                    changed |= Active.Remove(pair.Key);
            }
            if (idleDue && !input)
                foreach (var id in idleTargets)
                    if (!Active.ContainsKey(id))
                    {
                        Active[id] = new Shade { Idle = true };
                        changed = true;
                    }
            return changed;
        }
    }
}
