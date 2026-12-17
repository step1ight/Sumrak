// Build-time artwork for the monitor cards and application icon.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

class Artwork
{
    static Color C(string hex) { return ColorTranslator.FromHtml("#" + hex); }
    static Brush Ink(string hex) { return new SolidBrush(C(hex)); }
    static void Pine(Graphics g, Brush b, float x, float y, float h, Random r)
    {
        float w = h * (float)(.12 + r.NextDouble() * .07);
        g.FillRectangle(b,x-h*.018f,y-h*.85f,h*.036f,h*.89f);
        for (int i=0;i<8;i++)
        {
            float t = (i + 1f) / 8;
            float dy = y-h+h*.72f*t;
            float size = w*(.15f+t*.85f);
            g.FillPolygon(b,new PointF[]{new PointF(x-size,dy+h*.185f), new PointF(x,dy-h*.12f),
                 new PointF(x+size,dy+h*.16f),new PointF(x,dy+h*.14f)});
        }
    }
    static void Ridge(Graphics g, Random r, string color, float trees, params float[] points)
    {
        var path = new List<PointF>();
        using (Brush b=Ink(color))
        {
            path.Add(new PointF(-1,170));
            float rough=0;
            for(int x=0; x<=420; x++)
            {
                double pos=x*(points.Length-1)/420.0;
                int i=Math.Min((int)pos, points.Length-2);
                rough = .83f*rough+(float)(r.NextDouble()-.5)*1.65f;
                float y = (float)(points[i]+(points[i+1]-points[i])*(pos-i))+rough;
                path.Add(new PointF(x,y));
                if (trees>0 && r.NextDouble()<.48)
                    Pine(g,b,x,y+1,trees*(float)(.15+r.NextDouble()*.85),r);
            }
            path.Add(new PointF(421,170));
            g.FillPolygon(b,path.ToArray());
        }
    }
    static void Glow(Graphics g, Color c, int x, int y, int w, int h)
    {
        using(var p=new GraphicsPath())
        {
            p.AddEllipse(x-w,y-h,2*w,2*h);
            using(var b=new PathGradientBrush(p))
            {
                b.CenterColor=c; b.SurroundColors=new[]{ Color.FromArgb(0,c) };
                g.FillPath(b,p);
            }
        }
    }
    static void Scene(int variant, string colors)
    {
        string[] c=colors.Split(' ');
        var r = new Random(458+variant*42);
        int mx=variant==0?246:variant==1?166:234;
        int my=variant==1?55:54;
        using(var map=new Bitmap(1260,450))
        using(var g=Graphics.FromImage(map))
        {
            g.ScaleTransform(3,3);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var sky = new LinearGradientBrush(new Point(0,-2),new Point(0,116),C(c[0]),C(c[1])))
                g.FillRectangle(sky,0,0,420,150);
            Glow(g,Color.FromArgb(215,C(c[2])),mx,99,225,76);
            Glow(g,Color.FromArgb(100,C(c[2])),mx,my,62,62);
            using(var b = new SolidBrush(Color.FromArgb(22,C(c[8]))))
            for(int i=0;i<31;i++) {
                int x=r.Next(420), y=r.Next(50,102);
                g.FillEllipse(b,x,y,r.Next(10,124),r.Next(1,4)*.68f);
            }
            for(int i=0;i<220;i++)
            {
                float x=(float)r.NextDouble()*420, y=(float)r.NextDouble()*90;
                float rad=(float)r.NextDouble()*.7f+.13f;
                using(Brush b = new SolidBrush(Color.FromArgb(r.Next(65,240),C(c[8]))))
                {
                    g.FillEllipse(b,x-rad,y-rad,2*rad,2*rad);
                    if(i%20==1)
                    {
                        g.FillEllipse(b,x-.32f,y-2.25f,.64f,4.5f);
                        g.FillEllipse(b,x-1.9f,y-.36f,3.8f,.72f);
                    }
                }
            }
            using(var b=new SolidBrush(Color.FromArgb(28,C(c[8])))) {
                g.FillEllipse(b,mx-24,my-24,48,48); g.FillEllipse(b,mx-19,my-19,38,38);
            }
            using(var b=Ink(c[8])) g.FillEllipse(b,mx-15,my-15,30,30);
            if (variant==1) {
                Ridge(g,r,c[3],0,74,72,81,90,83,87,77,71,82,87,71,59,69,55,67,78,59,55,68);
                Ridge(g,r,c[4],0,55,59,72,86,91,98,89,91,79,84,69,80,78,71,59);
                Ridge(g,r,c[5],7,79,73,82,93,105,102,98,94,101,89,82,85,63);
                Ridge(g,r,c[6],10,75,82,98,112,115,119,117,115,105,99,91,80);
            } else {
                Ridge(g,r,c[3],0,81,74,69,79,66,58,69,61,74,77,83,79,89,82,76,67,79,69,63,56,67);
                Ridge(g,r,c[4],0,54,67,80,68,80,78,90,87,96,83,89,80,64,76,61);
                Ridge(g,r,c[5],6,62,80,76,86,88,103,97,104,93,88,76,75,78);
                Ridge(g,r,c[6],10,82,87,94,97,111,114,117,112,108,95,92,82,76);
            }
            using(var water = new LinearGradientBrush(new Point(0,108),new Point(0,152),C(c[1]),C(c[5])))
                g.FillRectangle(water,0,108,420,45);
            for(int i=0;i<240;i++) {
                float y=109+(float)r.NextDouble()*43;
                bool shimmer=i%3==0;
                float x=shimmer?mx+(float)(r.NextDouble()-.5)*(28+(y-108)*1.9f):r.Next(420);
                using(var p=new Pen(Color.FromArgb(shimmer?r.Next(80,195):r.Next(30,95),C(shimmer?c[8]:c[2])),.65f))
                    g.DrawLine(p,x-4,y,x+r.Next(3,shimmer?9:28),y);
            }
            if (variant==1) {
                Ridge(g,r,c[6],4,86,89,97,103,109,115,142,146,139,122,116,111,97,90,83);
                Ridge(g,r,c[7],17,85,99,112,131,144,149,160,156,150,137,126,121,111,91,74);
            } else {
                Ridge(g,r,c[6],5,80,83,95,101,104,113,115,118,143,150,119,114,110,95,85);
                Ridge(g,r,c[7],18,80,90,99,115,118,127,142,146,157,162,146,135,128,115,101);
            }
            using(Brush b=Ink(c[7]))
                for(int i=0;i<40;i++) {
                    int x=r.Next(86); int h=r.Next(45,96)-x/2;
                    Pine(g,b,i%2==0?x:420-x,153,h,r);
                }
            map.Save("sky"+variant+".png", ImageFormat.Png);
        }
    }
    static byte[] IconImage(int size)
    {
        using(var map=new Bitmap(size,size))
        using(var g=Graphics.FromImage(map))
        using(var stream=new MemoryStream())
        using(var path=new GraphicsPath())
        {
            g.ScaleTransform(size/64f,size/64f);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            path.AddArc(2,2,60,60,290,-282);
            path.AddBezier(61.7f,36.2f,37,51,16,19,42.3f,3.8f);
            path.CloseFigure();
            using(var b=new LinearGradientBrush(new Point(15,0),new Point(54,63),C("E1D7FF"),C("8351FA")))
                g.FillPath(b,path);
            using(var b=Ink("EEE8FF")) {
                g.FillPolygon(b,new Point[]{new Point(48,6),new Point(51,16),new Point(61,20),new Point(51,23),
                    new Point(48,34),new Point(44,23),new Point(34,20),new Point(44,16)});
            }
            map.Save(stream,ImageFormat.Png);
            return stream.ToArray();
        }
    }
    public static void Main()
    {
        Scene(0,"211A53 9770F4 FFAACF 9561CD 623FA9 432888 2A1856 160E34 FFF4FA");
        Scene(1,"091F49 45B9D2 ADF6E0 489ABB 226890 154977 112D53 08172E E1FFFF");
        Scene(2,"2C1F5B F38B72 FFDFAC D26E86 A24075 682752 441C4C 241336 FFFBD8");
        File.WriteAllBytes("logo.png",IconImage(128));
        int[] sizes={16,24,32,48,64,128,256};
        var images=new List<byte[]>();
        using(var writer=new BinaryWriter(File.Create("Sumrak.ico"))) {
            writer.Write((short)0); writer.Write((short)1); writer.Write((short)sizes.Length);
            int offset=6+16*sizes.Length;
            foreach(int size in sizes) {
                byte[] bytes=IconImage(size); images.Add(bytes);
                writer.Write((byte)size); writer.Write((byte)size); writer.Write((short)0);
                writer.Write((short)1); writer.Write((short)32); writer.Write(bytes.Length);
                writer.Write(offset); offset+=bytes.Length;
            }
            foreach(byte[] bytes in images) writer.Write(bytes);
        }
    }
}