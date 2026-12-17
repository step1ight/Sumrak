using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace Nocturne
{
    internal partial class AppWindow : Window
    {
        Action<int> record;
        Action back, refreshGroup;
        bool modal { get { return backdrop.Visibility==Visibility.Visible; } }

        void Preview(object sender,KeyEventArgs e)
        {
            if(!modal)return;
            if(e.Key==Key.Escape){e.Handled=true;Back();return;}
            if(record==null)return;
            var key=e.Key==Key.System?e.SystemKey:e.Key;
            if(key==Key.F4 && (Keyboard.Modifiers & ModifierKeys.Alt)!=0) return;
            if(key==Key.Tab || key==Key.Enter || key==Key.Space)return;
            e.Handled=true;
            int code=Shortcuts.FromEvent(e);
            if (!e.IsRepeat && !Shortcuts.Modifier(code))record(code);
        }
        void Back() {if(back!=null)back();else CloseDialog();}
        void CloseDialog()
        {
            record=null;back=null;refreshGroup=null;
            backdrop.Children.Clear(); backdrop.Visibility=Visibility.Collapsed;
            contentArea.Children[0].IsEnabled=true;
            aboutButton.IsEnabled=true;
            lastChange=Now;
        }
        StackPanel Dialog(string title,string subtitle,Action previous=null,FrameworkElement reader=null)
        {
            CloseDialog();HideNumbers();toast.Visibility=Visibility.Collapsed;
            contentArea.Children[0].IsEnabled=false;
            aboutButton.IsEnabled=false;
            back=previous;
            backdrop.Visibility=Visibility.Visible;
            var area=new StackPanel();
            var close=Symbol("close",L("Закрыть","Close"),Back);
            area.Children.Add(Space(Split(Txt(title,21,White,true),close),0,0,-8));
            area.Children.Add(Space(Memo(subtitle),0,3,0,13));
            FrameworkElement body;
            if(reader==null) body=Scroller(Space(area,24,15,24,18));
            else {
                // Keep the language switch and close button visible while scrolling.
                var dock=new DockPanel();
                DockPanel.SetDock(area,Dock.Top);
                dock.Children.Add(area);
                dock.Children.Add(reader);
                body=Space(dock,24,15,24,18);
            }
            var holder=Box(body,"#1C1C28",18,"#3B394C");
            holder.MaxWidth=444;holder.VerticalAlignment=VerticalAlignment.Center;
            KeyboardNavigation.SetTabNavigation(holder,KeyboardNavigationMode.Cycle);
            backdrop.Children.Add(Space(holder,14,12,14,14));
            close.Focus();
            return area;
        }

        void About()
        {
            string[] editions;
            using(var file=new System.IO.StreamReader(Resource("license")))
                editions=file.ReadToEnd().Replace("\r\n","\n").Split(new[]{"\n---\n"},2,StringSplitOptions.None);

            var text=Memo("","#D8D7E4");
            text.TextTrimming=TextTrimming.None;
            var scroll=Scroller(Space(text,14,11,9,12));
            scroll.Focusable=true;
            scroll.MaxHeight=430;
            var reader=Box(Space(scroll,0,3,3,3),"#14141E",11,Edge);
            var version=typeof(AppWindow).Assembly.GetName().Version.ToString(3);
            var area=Dialog("ScreenBlanker · "+L("Сумрак","Sumrak"),
                "v"+version+L("   ·   Автор — step1ight","   ·   By step1ight"),reader:reader);

            const string project="https://github.com/step1ight/ScreenBlanker";
            var link=Btn(project,delegate {
                try {System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(project){UseShellExecute=true});}
                catch(Exception) {Notify(L("Не удалось открыть ссылку в браузере.","Couldn’t open the link in your browser."));}
            });
            link.Foreground=B(Lavender);
            link.HorizontalAlignment=HorizontalAlignment.Left;
            link.Padding=new Thickness(7,0,7,0);
            link.Height=30;
            area.Children.Add(Space(link,-7,-10,0,12));

            Action<bool> show=delegate(bool english) {
                text.Text=editions[english && editions.Length>1 ? 1 : 0].Trim();
                scroll.ScrollToHome();
            };
            area.Children.Add(Choice(L("Лицензия","License"),"Русский","English",English,show));
            show(English);
        }

        static CheckBox Check(string text,bool value)
        {
            return new CheckBox {Content=Txt(text,14,White,true),IsChecked=value};
        }
        void Selection(StackPanel area,HashSet<string> selected,Action changed)
        {
            var choices=new StackPanel();
            foreach(var d in displays)
            {
                var c=Check(d.Number+"    "+ModelName(d)+(d.Screen.Primary?L("   ·   Основной","   ·   Primary"):""),selected.Contains(d.Id));
                c.Click+=delegate {
                    if(c.IsChecked==true)selected.Add(d.Id);else selected.Remove(d.Id);
                    if(changed!=null)changed();
                };
                choices.Children.Add(c);
            }
            area.Children.Add(Box(Space(choices,13,6,13,6),"#14141E",11,Edge));
        }

        void GroupOptions()
        {
            var area=Dialog(L("Группа мониторов","Monitor group"),L("Выбери экраны для одной кнопки и общей горячей клавиши. Выбор сохранится сразу.","Choose which monitors share a button and a shortcut. Your selection is saved automatically."));
            var toggle=Btn("",delegate{CloseDialog();Toggle(Settings.Group);},"Accent");
            Action label=delegate {
                string[] ids=Targets(Settings.Group);
                toggle.IsEnabled=ids.Length>0;
                toggle.Content=session.AllDark(ids)?L("Включить выбранные","Restore selected"):L("Погасить выбранные","Blank selected");
            };
            Selection(area,settings.Members,delegate {
                int code=Targets(Settings.Group).Length==0?0:settings.For(Settings.Group).Shortcut;
                if(!keys.Set(Settings.Group,code)) Notify(L("Клавиша группы занята. Назначь другую.","The group shortcut is in use. Choose another."));
                Save();label();
            });
            area.Children.Add(Space(KeyRow(Settings.Group),-8,7,-8));
            area.Children.Add(Space(ModeRow(Settings.Group),-8,0,-8,10));
            area.Children.Add(Space(Memo(L("Если погасить все экраны без таймера и клавиши, движение мыши вернёт изображение.","If all screens go black without a timer or shortcut, move the mouse to bring them back.")),0,0,0,15));
            refreshGroup=label;label();area.Children.Add(toggle);
        }
        void ReturnTo(string id) { if(id==Settings.Group)GroupOptions();else CloseDialog(); }

        void Capture(string id)
        {
            if(id==Settings.Group && Targets(id).Length==0) {Notify(L("Сначала выбери мониторы группы.","Choose monitors for the group first."));return;}
            var p=settings.For(id);
            var area=Dialog(L("Горячая клавиша","Keyboard shortcut"),NameOf(id)+L("   ·   Нажми одну клавишу или сочетание, например Ctrl + Alt + 1.","   ·   Press a key or a combination such as Ctrl + Alt + 1."),delegate{ReturnTo(id);});
            int choice=p.Shortcut;
            var display=Txt(choice==0?L("Жду нажатия…","Press a key…"):Shortcuts.Name(choice),21,Lavender,true);
            display.HorizontalAlignment=HorizontalAlignment.Center;
            var box=Box(display,"#141221",12,"#7661BC");box.Height=79;
            area.Children.Add(box);
            var msg=Memo(L("Работает и в других программах. Одиночная клавиша станет недоступна при вводе текста.","Shortcuts work in all apps. A single key used here will no longer be available for typing."));
            area.Children.Add(Space(msg,0,13,0,20));
            var accept=Btn(L("Сохранить","Save"),delegate {
                if(keys.Set(id,choice)) {p.Shortcut=choice;Save();ReturnTo(id);}
                else {msg.Text=L("Клавиша уже занята или зарезервирована Windows. Попробуй другую.","This shortcut is in use or reserved by Windows. Try another."); msg.Foreground=B(Peach);}
            },"Accent");
            accept.MinWidth=140; accept.IsEnabled=choice!=0;
            var remove=Btn(L("Убрать клавишу","Remove shortcut"),delegate{keys.Set(id,0);p.Shortcut=0;Save();ReturnTo(id);});
            remove.IsEnabled=p.Shortcut!=0;
            area.Children.Add(Split(remove,accept));
            record=delegate(int code)
            {
                bool valid=Shortcuts.Valid(code);
                choice=valid?code:0;
                accept.IsEnabled=valid;display.Text=valid?Shortcuts.Name(code):L("Другая клавиша","Try another key");
                msg.Foreground=B(valid?Sub:Peach);
                msg.Text=valid?L("Проверь сочетание и нажми «Сохранить». Для замены просто нажми другие клавиши.","Choose Save to confirm, or press different keys to change the shortcut."):
                    L("Эту клавишу нельзя использовать. Попробуй F8 или сочетание с Ctrl.","This key isn’t available. Try F8 or a combination with Ctrl.");
            };
        }

        Func<int> Interval(StackPanel holder,int seconds)
        {
            int unit=seconds%3600==0?3600:seconds%60==0?60:1;
            var input=new TextBox {Text=(seconds/unit).ToString(),MaxLength=5,Width=100};
            Hint(input,L("Длительность от 1 секунды до 24 часов","Duration from 1 second to 24 hours"));
            input.GotKeyboardFocus+=delegate { input.SelectAll(); };
            var list=new UniformGrid{Columns=3,Rows=1};
            var buttons=new Dictionary<int,Button>();
            Action refreshUnits=delegate {
                foreach(var kv in buttons) {
                    kv.Value.Background=B(kv.Key==unit?"#3D335F":"Transparent");
                    kv.Value.Foreground=B(kv.Key==unit?"#CEC0FF":Sub);
                }
            };
            foreach(int v in new[]{1,60,3600})
            {
                var b=Btn(v==1?L("Сек","Sec"):v==60?L("Мин","Min"):L("Часы","Hours"),delegate{unit=v;refreshUnits();});
                b.Height=36;b.Padding=new Thickness(5,0,5,0);buttons.Add(v,b);list.Children.Add(b);
            }
            refreshUnits();
            var dock=new DockPanel();DockPanel.SetDock(input,Dock.Left);dock.Children.Add(Space(input,0,0,12));
            dock.Children.Add(Box(Space(list,3,3,3,3),"#12121C",11));
            holder.Children.Add(dock);
            var info=Memo(L("От 1 секунды до 24 часов.","From 1 second to 24 hours."),Muted); info.FontSize=13;
            holder.Children.Add(Space(info,0,5));
            return delegate {
                int n;
                if(!int.TryParse(input.Text,out n) || n<1 || n>86400/unit) {
                    info.Text=L("Введи целое число от 1 до ","Enter a whole number from 1 to ")+(86400/unit)+".";info.Foreground=B(Peach);
                    input.Focus();input.SelectAll();return 0;
                }
                return n*unit;
            };
        }

        void ModeOptions(string id)
        {
            var p=settings.For(id);
            bool timed=p.Timed;
            var area=Dialog(L("Режим затемнения","Blanking mode"),NameOf(id)+L("   ·   Для кнопки и горячей клавиши","   ·   Applies to the button and shortcut"),delegate{ReturnTo(id);});
            var controls=new StackPanel();
            var getSeconds=Interval(controls,p.Seconds);
            var description=Memo("");
            bool bound=keys.Get(id)!=0;
            string off=bound ? L("Повторное нажатие «","Press ")+Shortcuts.Name(keys.Get(id))+L("» или кнопки вернёт изображение."," or the button again to restore the screen.") :
                L("Верни изображение кнопкой. Если погаснут все экраны, подвигай мышью или нажми клавишу.","Use the button to restore the screen. If all screens go black, move the mouse or press a key.");
            var modes=new UniformGrid { Columns=2,Rows=1 };
            var left=WithIcon("infinity",L("До повтора","Until toggled"),delegate{},"Quiet");
            var right=WithIcon("timer",L("По таймеру","Timer"),delegate{},"Quiet");
            Action update=delegate {
                left.Background=right.Background=B("#15151E");
                left.BorderBrush=right.BorderBrush=B(Edge);
                var active=timed?right:left;
                active.Background=B("#382F57");active.BorderBrush=B("#A992FF");
                description.Text=timed?L("Экран включится сам. Повторное нажатие вернёт изображение раньше.","The display will return automatically. Press again to restore it sooner."):off;
                controls.Visibility=timed?Visibility.Visible:Visibility.Collapsed;
            };
            left.Click+=delegate {timed=false;update();};
            right.Click+=delegate {timed=true;update();};
            left.Height=right.Height=45;
            modes.Children.Add(Space(left,0,0,4)); modes.Children.Add(Space(right,4));
            update();
            area.Children.Add(modes);
            area.Children.Add(Space(description,0,14,0,16));
            area.Children.Add(Space(controls,0,0,0,16));
            if(Targets(id).Any(session.Active.ContainsKey))area.Children.Add(Space(Memo(L("Изменения применятся при следующем затемнении.","Changes will apply the next time you blank the screen."),Peach),0,0,0,14));
            area.Children.Add(Btn(L("Сохранить","Save"),delegate{
                int seconds=timed?getSeconds():p.Seconds;
                if(seconds==0)return;
                p.Seconds=seconds;p.Timed=timed;Save();ReturnTo(id);
            },"Accent"));
        }
        Grid Choice(string name,string first,string second,bool rightSelected,Action<bool> select)
        {
            var left=Btn(first,delegate{});
            var right=Btn(second,delegate{});
            left.Height=right.Height=34;
            left.Padding=right.Padding=new Thickness(6,0,6,0);
            Action<bool> paint=delegate(bool rightActive) {
                left.Background=right.Background=Brushes.Transparent;
                left.Foreground=right.Foreground=B(Sub);
                var selected=rightActive?right:left;
                selected.Background=B("#3D335F");selected.Foreground=B("#D8CDFF");
            };
            paint(rightSelected);
            left.Click+=delegate{paint(false);select(false);};
            right.Click+=delegate{paint(true);select(true);};
            var pair=new UniformGrid{Rows=1,Columns=2,Width=244};
            pair.Children.Add(left);pair.Children.Add(right);
            var box=Box(Space(pair,3,3,3,3),"#12121C",11);
            return Space(Split(Txt(name,14,White,true),box),0,0,0,8);
        }

        void Options()
        {
            if(modal && record!=null) {Back();return;}
            var selected=new HashSet<string>(settings.IdleTargets);
            if(!settings.Idle && !displays.Any(d=>selected.Contains(d.Id)))
                foreach(var d in displays)selected.Add(d.Id);
            bool? launch;
            try {launch=startup.Enabled;} catch(Exception) {launch=null;}
            OptionsPage(selected,settings.Idle,settings.Awake,settings.IdleSeconds,launch,launch==true,settings.MoveAllWindows);
        }

        void OptionsPage(HashSet<string> selected,bool automaticDraft,bool awakeDraft,int draftSeconds,bool? launch,bool launchDraft,bool moveAll)
        {
            var area=Dialog(L("Настройки","Settings"),L("При включении монитора окна вернутся на свои места.","Windows move back when their monitor lights up."));
            var idle=Check(L("Гасить после простоя","Blank monitors when idle"),automaticDraft);
            Hint(idle,L("После простоя экраны разбудит мышь или клавиша.","Move the mouse or press a key to wake idle screens."));
            var awake=Check(L("Не давать ПК и экранам засыпать","Keep the computer and displays awake"),awakeDraft);
            var autoStart=Check(L("Запускать вместе с Windows","Start with Windows"),launchDraft);
            autoStart.IsEnabled=launch.HasValue;
            Hint(autoStart,launch.HasValue?L("При входе в Windows приложение откроется в трее. Экраны останутся включёнными.","Starts in the tray at sign-in. All screens stay visible."):
                L("Не удалось прочитать ярлык автозагрузки.","Couldn’t read the startup shortcut."));
            var controls=new StackPanel();
            var duration=Interval(controls,draftSeconds);
            Action<bool> setLanguage=delegate(bool english) {
                if(English==english) return;
                int seconds=duration();
                English=settings.English=english;
                Navigation();TrayLanguage();
                OptionsPage(selected,idle.IsChecked==true,awake.IsChecked==true,seconds>0?seconds:draftSeconds,launch,autoStart.IsChecked==true,moveAll);
                Save();
            };
            area.Children.Add(Choice(L("Язык","Language"),"RU  ·  Русский","EU  ·  English",English,setLanguage));
            area.Children.Add(Choice(L("Переносить","Move"),L("Все окна","All windows"),
                L("Только Сумрак","Sumrak only"),!moveAll,delegate(bool onlyApp){moveAll=!onlyApp;}));

            var targets=new StackPanel();
            Selection(targets,selected,null);
            controls.Children.Add(Space(targets,0,6));
            var note=Memo(L("Двойной щелчок по чёрному экрану вернёт все мониторы.","Double-click a black screen to restore all monitors."),Muted);
            note.FontSize=13;
            Action update=delegate{
                bool show=idle.IsChecked==true;
                controls.Visibility=show?Visibility.Visible:Visibility.Collapsed;
                note.Visibility=show?Visibility.Collapsed:Visibility.Visible;
                if(show)idle.Content=Txt(L("Гасить выбранные мониторы после простоя","Blank selected monitors when idle"),14,White,true);
                else idle.Content=Txt(L("Гасить после простоя","Blank monitors when idle"),14,White,true);
            };
            idle.Click+=delegate{update();};update();
            area.Children.Add(idle);area.Children.Add(Space(controls,0,5,0,5));
            area.Children.Add(awake);
            area.Children.Add(autoStart);
            area.Children.Add(Space(note,0,3));
            area.Children.Add(Space(Btn(L("Сохранить","Save"),delegate{
                bool automatic=idle.IsChecked==true;
                int seconds=automatic?duration():settings.IdleSeconds;
                if(seconds==0)return;
                if(automatic&&!displays.Any(d=>selected.Contains(d.Id))) { Notify(L("Выбери хотя бы один монитор.","Select at least one monitor."));return;}
                if(launch.HasValue && launch.Value!=(autoStart.IsChecked==true)) {
                    try {startup.Set(autoStart.IsChecked==true);}
                    catch(Exception) { Notify(L("Не удалось изменить автозагрузку. Проверь доступ к папке автозагрузки.","Couldn’t change startup. Check access to your Startup folder."));return;}
                }
                bool motionChanged=settings.MoveAllWindows!=moveAll;
                settings.MoveAllWindows=moveAll;
                settings.Idle=automatic;settings.IdleSeconds=seconds;
                settings.Awake=awake.IsChecked==true;
                settings.IdleTargets.Clear();settings.IdleTargets.UnionWith(selected);
                ApplyPower();Save();CloseDialog();
                if(motionChanged && curtains.Count>0)Sync();
            },"Accent"),0,12));
        }
    }
}
