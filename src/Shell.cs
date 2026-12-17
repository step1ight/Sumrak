using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Shell;

namespace Nocturne
{
    internal partial class AppWindow : Window
    {
        readonly Grid layout=new Grid(), contentArea=new Grid(), backdrop=new Grid();
        readonly WrapPanel cards=new WrapPanel {HorizontalAlignment=HorizontalAlignment.Center};
        readonly Dictionary<string,TextBlock> deadlines = new Dictionary<string,TextBlock>();
        readonly Border bottom=new Border();
        TextBlock total;
        readonly Border titleBar=new Border(), commands=new Border();
        readonly Border toast=new Border {Visibility=Visibility.Collapsed,IsHitTestVisible=false, HorizontalAlignment=HorizontalAlignment.Center,
            VerticalAlignment=VerticalAlignment.Bottom, Background=B("#383547"), BorderBrush=B("#575268"),
            BorderThickness=new Thickness(1), Padding=new Thickness(17,11,17,11), CornerRadius=new CornerRadius(12), MaxWidth=440};
        Button maximize, groupButton, identify, aboutButton;
        ScrollViewer scroll;
        long toastUntil;

        void Build()
        {
            using(var stream=Resource("theme")) Resources=(ResourceDictionary)XamlReader.Load(stream);
            FontFamily=new FontFamily("Segoe UI"); FontSize=14; Icon=Bitmap("logo");
            WindowStyle=WindowStyle.None;
            Background=B(Base); Foreground=B(White); UseLayoutRounding=true;
            TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
            RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.HighQuality);
            WindowStartupLocation=WindowStartupLocation.CenterScreen;
            Width=displays.Length==1 ? 506 : 840; Height=636;
            Width=Math.Min(Width,SystemParameters.WorkArea.Width-16);
            Height=Math.Min(Height,SystemParameters.WorkArea.Height-16);
            MinWidth=Math.Min(474,Width); MinHeight=Math.Min(412,Height);
            WindowChrome.SetWindowChrome(this,new WindowChrome {CaptionHeight=56,GlassFrameThickness=new Thickness(0),CornerRadius=new CornerRadius(0),
                ResizeBorderThickness=new Thickness(6),UseAeroCaptionButtons=false});
            Content=layout;
            layout.RowDefinitions.Add(new RowDefinition {Height=new GridLength(57)});
            layout.RowDefinitions.Add(new RowDefinition());
            layout.Children.Add(titleBar);
            var line=Rule(); line.VerticalAlignment=VerticalAlignment.Bottom; layout.Children.Add(line);
            Grid.SetRow(contentArea,1); layout.Children.Add(contentArea);
            var page=new DockPanel(); contentArea.Children.Add(page);
            bottom.Background=B("#15151F");bottom.BorderBrush=B(Edge);bottom.BorderThickness=new Thickness(0,1,0,0);
            bottom.Height=73;DockPanel.SetDock(bottom,Dock.Bottom);page.Children.Add(bottom);
            DockPanel.SetDock(commands,Dock.Top);page.Children.Add(commands);
            Navigation();
            scroll=Scroller(Space(cards,20,0,20,0));

            scroll.SizeChanged+=delegate {ResizeCards();};
            scroll.ScrollChanged+=delegate(object o, ScrollChangedEventArgs e) {if(e.ViewportWidthChange!=0) ResizeCards();};
            page.Children.Add(scroll);
            backdrop.Background=B("#BA07070E"); backdrop.Visibility=Visibility.Collapsed;
            backdrop.MouseLeftButtonDown+=delegate(object sender, MouseButtonEventArgs e) { if(e.OriginalSource==backdrop) Back(); };
            contentArea.Children.Add(backdrop);
            contentArea.Children.Add(Space(toast,15,0,15,17));
            StateChanged+=delegate {
                bool big=WindowState==WindowState.Maximized;
                layout.Margin=new Thickness(big ? 8 : 0);
                maximize.Content=IconShape(big?"restore":"max",17,Sub);
                Hint(maximize,big?L("Восстановить","Restore"):L("Развернуть","Maximize"));
                if (WindowState==WindowState.Minimized && tray!=null) Hide();
            };
            PreviewKeyDown+=Preview;
            SizeChanged+=delegate { UpdateHeading(); RenderBar(); };
        }

        void Navigation()
        {
            Title=L("Сумрак","Sumrak");
            var brand=Row(new Image {Source=Bitmap("logo"), Width=28, Height=28}, Space(Txt(L("Сумрак","Sumrak"),19,White,true),10));
            maximize=WindowState==WindowState.Maximized?Symbol("restore",L("Восстановить","Restore"),Maximize):Symbol("max",L("Развернуть","Maximize"),Maximize);
            aboutButton=Symbol("info",L("О программе","About"),About);
            var prefs=WithIcon("gear",L("Настройки","Settings"),Options,null,Sub);
            var sys=Row(aboutButton,prefs,Space(new Border {Width=1,Height=18,Background=B(Edge)},7,0,10),
                Symbol("min",L("Свернуть в трей","Minimize to tray"),Minimize),maximize,Symbol("close",L("Закрыть и вернуть изображение","Quit and restore all screens"),Close));
            WindowChrome.SetIsHitTestVisibleInChrome(sys,true);
            titleBar.Child=Space(Split(brand,sys),25,0,11);
            total=Txt(displays.Length.ToString(),13,Lavender,true);
            var count=Box(Space(total,10,3,10,4),"#27223E",12);
            count.VerticalAlignment=VerticalAlignment.Center;
            var title=Row(Txt(L("Мониторы","Monitors"),26,White,true),Space(count,12,4));
            groupButton=WithIcon("group",L("Группа","Group"),GroupOptions,"Quiet");
            Hint(groupButton,L("Выбрать несколько экранов и назначить общую клавишу","Choose monitors and set a shared shortcut"));
            identify=WithIcon("identify",L("Определить","Identify"),Identify,null,Sub);
            Hint(identify,L("Показать номера на активных экранах","Show numbers on active monitors"));
            var heading=Space(Split(title,Row(identify,Space(groupButton,8))),29,22,29,21);
            commands.Child=heading;
            UpdateHeading();
        }

        void UpdateHeading()
        {
                bool compact=ActualWidth<612;
                groupButton.Visibility=displays.Length<=1&&settings.For(Settings.Group).Shortcut==0?Visibility.Collapsed:Visibility.Visible;
                identify.Content=compact&&groupButton.Visibility==Visibility.Visible ? (object)IconShape("identify",18,Sub) : Row(IconShape("identify",18,Sub),Space(Txt(L("Определить","Identify"),14,Sub,true),9));
        }

        void Maximize() { WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized; }
        void Minimize() { WindowState=WindowState.Minimized; }
        void ResizeCards()
        {
            if (scroll==null || scroll.ViewportWidth<350 || displays.Length==0) return;
            double available=scroll.ViewportWidth-40;
            int columns=Math.Min(displays.Length,Math.Max(1,(int)(available/351)));
            double cell=Math.Min(520,Math.Floor(available/columns));
            cards.Width=columns*cell; cards.ItemWidth=cell;
        }
        void DrawCards()
        {
            total.Text=displays.Length.ToString();
            UpdateHeading();
            deadlines.Clear();cards.Children.Clear();
            for (int i=0;i<displays.Length;i++)
                cards.Children.Add(Space(MonitorCard(displays[i],i),9,0,9,18));
            ResizeCards();
            RenderBar(); UpdateTimes();
        }

        void RenderBar()
        {
            if(keys==null) return;
            var code=keys.Get(Shortcuts.Rescue);
            var back=WithIcon("return",L("Вернуть все","Restore all"),Reveal,null,session.Active.Count>0 ? Lavender : White);
            back.Padding=new Thickness(6,0,8,0);
            Hint(back,L("Вернуть изображение на всех мониторах","Restore all monitors"));
            var rescue=Row(back);
            if (code!=0)
            {
                bool first=true;
                foreach(string s in Shortcuts.Name(code).Split(new[]{" + "},StringSplitOptions.None)) {
                    if(!first)rescue.Children.Add(Space(Txt("+",12,Muted),5,0,5));
                    first=false;
                    var cap=Box(Space(Txt(s,12,Sub,true),8,4,8,5),"#22222E",6,"#373746");
                    cap.VerticalAlignment=VerticalAlignment.Center;
                    rescue.Children.Add(cap);
                }
            }
            var idle=WithIcon("timer",ActualWidth>=598 ? (L("Простой  ·  ","Idle  ·  ")+(settings.Idle?Duration(settings.IdleSeconds):L("Выкл.","Off"))) :
                (settings.Idle ? Duration(settings.IdleSeconds) : L("Простой","Idle")),Options,null,settings.Idle ? Mint : Sub);
            idle.Padding=new Thickness(8,0,6,0);
            ((StackPanel)idle.Content).Children.Add(Space(IconShape("arrow",14,Muted),8));
            bottom.Child=Space(Split(rescue,idle),22,0,22);
        }

        Border MonitorCard(DisplayInfo d,int i)
        {
            Shade state; bool dark=session.Active.TryGetValue(d.Id,out state);
            var p=settings.For(d.Id);
            var column=new StackPanel();
            var banner=new Grid {Height=137};
            var art=new ImageBrush(Bitmap("sky"+(i%3))) {Stretch=Stretch.Fill, Opacity=dark?.28:1};
            banner.Children.Add(new Border {CornerRadius=new CornerRadius(16,16,0,0),Background=art});
            var number=Row(Txt(d.Number.ToString(),15,White,true));
            if(d.Screen.Primary)
            {
                number.Children.Add(Space(new Border {Width=1,Height=12,Background=B("#65FFFFFF")},9,0,9));
                number.Children.Add(Txt(L("Основной","Primary"),12,White,true));
            }
            var badge=Box(Space(number,11,4,11,5),"#B0131027",9,"#24FFFFFF");
            var flag=Txt(dark?L("Погашен","Blanked"):L("Включён","Active"),12,dark?Lavender:Mint,true);
            var status=Box(Space(Row(new Ellipse{Height=7,Width=7,Fill=B(dark?Lavender:Mint)},Space(flag,7)),11,6,11,6),"#C2111121",16,"#1CFFFFFF");
            var top=Space(Split(badge,status),15,14,15);top.VerticalAlignment=VerticalAlignment.Top;
            banner.Children.Add(top);
            if(dark) {
                var note=Txt(state.Idle?L("После простоя","Idle"):state.Until>0?"":state.WakeOnInput?L("До движения мыши","Move the mouse"):L("До повтора","Until toggled"),20,White,true);
                if(state.Until>0) deadlines[d.Id]=note;
                var clock=Row(IconShape(state.Until>0?"timer":"moon",22,Lavender),Space(note,10));
                clock.HorizontalAlignment=HorizontalAlignment.Center;banner.Children.Add(Space(clock,0,23));
            }
            column.Children.Add(banner);
            var desc=new StackPanel();
            var model=Txt(ModelName(d),21,White,true); model.ToolTip=ModelName(d);
            desc.Children.Add(model);
            var rect=d.Screen.Bounds;
            desc.Children.Add(Space(Txt(rect.Width+" × "+rect.Height+(d.Hz>0?"   ·   "+d.Hz+L(" Гц"," Hz"):""),14,Sub),0,3,0,14));
            desc.Children.Add(Rule());
            desc.Children.Add(Space(KeyRow(d.Id),-9,5,-9));
            desc.Children.Add(Space(ModeRow(d.Id),-9,0,-9,12));
            var toggle=Btn(null,delegate{ Toggle(d.Id); },"Accent");
            toggle.Content=Row(IconShape(dark?"sun":"moon",19,"#19102F"),Space(Txt(dark?L("Включить","Restore"):L("Погасить","Blank"),15,"#19102F",true),9));
            if(dark)toggle.Background=B(Mint);
            Hint(toggle,(dark?L("Включить ","Restore "):L("Погасить ","Blank "))+ModelName(d)+(dark?"":p.Timed?L(" на "," for ")+Duration(p.Seconds):keys.Get(d.Id)!=0?L(" до повторного нажатия"," until toggled again"):
                L(". Если погаснут все экраны, подвигай мышью или нажми клавишу.",". If all screens go black, move the mouse or press a key.")));
            desc.Children.Add(toggle);
            column.Children.Add(Space(desc,21,15,21,21));
            return Box(column,Card,17,dark?"#7563B8":Edge);
        }

        Button KeyRow(string id)
        {
            var p=settings.For(id);
            bool bound=p.Shortcut!=0, conflict=bound && keys.Get(id)==0;
            var v=Txt(bound ? Shortcuts.Name(p.Shortcut) : L("Назначить","Assign"),13,conflict?Peach:Lavender,true);
            v.MaxWidth=150;
            var label=Row();
            if(!bound)label.Children.Add(Space(IconShape("plus",14,Lavender),0,0,5));
            if(conflict)label.Children.Add(Space(IconShape("info",15,Peach),0,0,6));
            label.Children.Add(v);
            var b=Btn(null,delegate{Capture(id);},"Panel");
            b.Content=Split(Row(IconShape("keyboard",19,Muted),Space(Txt(L("Клавиша","Shortcut"),14,Sub),10)),
                Box(Space(label,10,5,10,6),conflict?"#392B28":"#29243F",8));
            Hint(b,conflict?L("Клавиша занята. Выбери другую.","Shortcut in use. Choose another."):(bound?L("Изменить или убрать ","Edit or remove ")+Shortcuts.Name(p.Shortcut):L("Назначить горячую клавишу","Assign a keyboard shortcut")));
            return b;
        }
        Button ModeRow(string id)
        {
            var p=settings.For(id);
            var b=Btn(null,delegate{ModeOptions(id);},"Panel");
            b.Content=Split(Row(IconShape("time",18,Muted),Space(Txt(L("Режим","Mode"),14,Sub),11)),
                Row(Txt(p.Timed?L("На ","For ")+Duration(p.Seconds):L("До повтора","Until toggled"),14,White,true),Space(IconShape("arrow",15,Muted),9)));
            Hint(b,L("Выбрать режим и настроить таймер","Choose a mode and set the timer"));
            return b;
        }
        static string Duration(int seconds)
        {
            return seconds%3600==0?(seconds/3600)+L(" ч"," h"):seconds%60==0?(seconds/60)+L(" мин"," min"):seconds+L(" сек"," sec");
        }
        void UpdateTimes()
        {
            foreach(var item in deadlines) {
                Shade state;
                if(!session.Active.TryGetValue(item.Key,out state))continue;
                long seconds=Math.Max(0,(state.Until-Now+999)/1000);
                item.Value.Text=string.Format("{0}{1:00}:{2:00}",seconds>=3600?seconds/3600+":":"",seconds/60%60,seconds%60);
            }
        }
        void Notify(string text)
        {
            toast.Child=Memo(text,White);toast.Visibility=Visibility.Visible;
            toastUntil=Now+4800;
            toast.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(150)));
        }
    }
}
