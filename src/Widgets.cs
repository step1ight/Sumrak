using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace Nocturne
{
    internal partial class AppWindow : Window
    {
        const string White="#F4F3FC", Sub="#B3B2C4", Muted="#9998B0", Lavender="#B9A6FF",
            Edge="#30303F", Card="#1A1A25", Base="#101018", Mint="#79E4BC", Peach="#FFC195";
        static readonly Dictionary<string,string> Icons = new Dictionary<string,string> {
            {"moon","M21 14A9 9 0 0 1 10 3A9.2 9.2 0 1 0 21 14Z"},
            {"sun","M17 12A5 5 0 1 1 7 12A5 5 0 1 1 17 12 M12 2V4 M12 20V22 M2 12H4 M20 12H22 M5 5L6.5 6.5 M17.5 17.5L19 19 M5 19L6.5 17.5 M17.5 6.5L19 5"},
            {"gear","M9 4L10 2H14L15 4L17 5L19.5 5L21.5 8.5L20 11V13L21.5 15.5L19.5 19H17L15 20L14 22H10L9 20L7 19H4.5L2.5 15.5L4 13V11L2.5 8.5L4.5 5H7Z M15.5 12A3.5 3.5 0 1 1 8.5 12A3.5 3.5 0 1 1 15.5 12"},
            {"identify","M8 3H4Q3 3 3 4V8 M16 3H20Q21 3 21 4V8 M3 16V20Q3 21 4 21H8 M16 21H20Q21 21 21 20V16 M9.5 10L12 8V16 M10 16H14"},
            {"group","M4 5H14Q16 5 16 7V14Q16 16 14 16H4Q2 16 2 14V7Q2 5 4 5Z M9 16V19 M6 19H12 M19 8H20Q22 8 22 10V17Q22 19 20 19H16"},
            {"keyboard","M4 5H20Q22 5 22 7V17Q22 19 20 19H4Q2 19 2 17V7Q2 5 4 5Z M6 9H6.1 M10 9H10.1 M14 9H14.1 M18 9H18.1 M6 12H6.1 M10 12H10.1 M14 12H14.1 M18 12H18.1 M8 15H16"},
            {"time","M21.2 12A9.2 9.2 0 1 1 2.8 12A9.2 9.2 0 1 1 21.2 12 M12 6.8V12L15.6 14.1"},
            {"timer","M20 13.5A8 8 0 1 1 4 13.5A8 8 0 1 1 20 13.5 M10 2H14 M12 5V2 M18 7L20 5 M12 13.5L15 10"},
            {"infinity","M12 12C9.2 8.3 7.6 7.5 6 7.5C.4 7.5 .4 16.5 6 16.5C10 16.5 14 7.5 18 7.5C23.6 7.5 23.6 16.5 18 16.5C16.5 16.5 14.8 15.5 12 12Z"},
            {"arrow","M9 6L15 12L9 18"}, {"down","M6 9L12 15L18 9"},
            {"back","M19 12H5 M11 6L5 12L11 18"},
            {"plus","M12 5V19 M5 12H19"}, {"close","M5 5L19 19 M5 19L19 5"},
            {"min","M4 12H20"}, {"max","M5 5H19V19H5Z"},
            {"restore","M4 8H16V20H4Z M8 8V4H20V16H16"},
            {"return","M3 4V10H9 M3 10A9.1 9.1 0 1 1 3.8 16"},
            {"check","M4 12L10 18L20 6"},
            {"info","M22 12A10 10 0 1 1 2 12A10 10 0 1 1 22 12 M12 11V16 M12 7.5V7.6"},
            {"screen","M4 4H20Q22 4 22 6V16Q22 18 20 18H4Q2 18 2 16V6Q2 4 4 4Z M12 18V21 M8 21H16"}
        };
        static Stream Resource(string key) { return Assembly.GetExecutingAssembly().GetManifestResourceStream(key); }
        static readonly Dictionary<string,Brush> BrushesByName = new Dictionary<string,Brush>();
        static Brush B(string hex)
        {
            Brush b;
            if(!BrushesByName.TryGetValue(hex,out b))
            {
                b=(SolidColorBrush)new BrushConverter().ConvertFromString(hex);
                b.Freeze(); BrushesByName[hex]=b;
            }
            return b;
        }
        static readonly Dictionary<string,BitmapImage> Pictures=new Dictionary<string,BitmapImage>();
        static BitmapImage Bitmap(string key)
        {
            BitmapImage pic;
            if(!Pictures.TryGetValue(key, out pic))
            {
                using(var stream=Resource(key)) {
                    pic=new BitmapImage(); pic.BeginInit(); pic.CacheOption=BitmapCacheOption.OnLoad;
                    pic.StreamSource=stream; pic.EndInit(); pic.Freeze();
                }
                Pictures[key]=pic;
            }
            return pic;
        }
        static FrameworkElement IconShape(string name, double size, string color)
        {
            var canvas=new Canvas { Width=24, Height=24 };
            canvas.Children.Add(new System.Windows.Shapes.Path {
                Stroke=B(color), StrokeThickness=1.85, Data=Geometry.Parse(Icons[name]),
                StrokeStartLineCap=PenLineCap.Round, StrokeEndLineCap=PenLineCap.Round, StrokeLineJoin=PenLineJoin.Round
            });
            return new Viewbox { Width=size,Height=size,Child=canvas,VerticalAlignment=VerticalAlignment.Center };
        }
        static TextBlock Txt(string text,double size=14,string color=White,bool bold=false)
        {
            return new TextBlock { Text=text, Foreground=B(color), FontSize=size, VerticalAlignment=VerticalAlignment.Center,
                FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal, TextTrimming=TextTrimming.CharacterEllipsis };
        }
        static TextBlock Memo(string text, string color=Sub)
        {
            var t=Txt(text,14,color); t.TextWrapping=TextWrapping.Wrap; t.LineHeight=21; return t;
        }
        static StackPanel Row(params UIElement[] items)
        {
            var r=new StackPanel { Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center };
            foreach (var i in items) r.Children.Add(i);
            return r;
        }
        static Grid Split(FrameworkElement left,FrameworkElement right)
        {
            var g=new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(1,GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width=GridLength.Auto });
            left.HorizontalAlignment=HorizontalAlignment.Left; right.HorizontalAlignment=HorizontalAlignment.Right;
            Grid.SetColumn(right,1);
            g.Children.Add(left);g.Children.Add(right);return g;
        }
        static T Space<T>(T control,double left=0,double top=0,double right=0,double bottom=0) where T:FrameworkElement
        {
            control.Margin=new Thickness(left,top,right,bottom);
            return control;
        }
        static Border Box(UIElement child,string color,double radius=10,string line=null)
        {
            return new Border{Child=child,Background=B(color),CornerRadius=new CornerRadius(radius),BorderThickness=new Thickness(line==null?0:1),BorderBrush=line==null?null:B(line)};
        }
        static Border Rule() { return new Border {Background=B(Edge),Height=1}; }
        static void Hint(FrameworkElement target,string text)
        {
            target.ToolTip=text; ToolTipService.SetInitialShowDelay(target,500);
            AutomationProperties.SetName(target,text);
        }
        Button Btn(string title,Action action,string style=null)
        {
            var b=new Button {Content=title,HorizontalContentAlignment=style=="Panel"?HorizontalAlignment.Stretch:HorizontalAlignment.Center};
            if(style!=null) b.Style=(Style)Resources[style];
            b.Click+=delegate { action(); };
            if(title!=null) AutomationProperties.SetName(b,title);
            return b;
        }
        Button WithIcon(string symbol,string caption,Action action,string style=null,string color=White)
        {
            var button=Btn(caption,action,style);
            button.Content=Row(IconShape(symbol,18,color),Space(Txt(caption,14,color,true),9));
            return button;
        }
        Button Symbol(string icon,string tip,Action action)
        {
            var b=Btn(null,action); b.Width=38; b.Padding=new Thickness(0);
            b.Content=IconShape(icon,17,Sub); Hint(b,tip); return b;
        }
        static ScrollViewer Scroller(UIElement item)
        {
            return new ScrollViewer{ Content=item, VerticalScrollBarVisibility=ScrollBarVisibility.Auto, HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,
                PanningMode=PanningMode.VerticalOnly,Focusable=false };
        }
    }
}
