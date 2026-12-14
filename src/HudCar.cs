using System;
using System.Drawing;
using System.Drawing.Drawing2D;

static class HudCar
{
    static Color C(int rgb) { return Color.FromArgb(255, rgb >> 16, (rgb >> 8) & 255, rgb & 255); }
    static PointF[] Points(float[] f)
    {
        PointF[] p = new PointF[f.Length / 2];
        for (int i = 0; i < p.Length; ++i) p[i] = new PointF(f[2*i], f[2*i+1]);
        return p;
    }
    static void Fill(Graphics g,int color, params float[] f)
    {
        using (SolidBrush b = new SolidBrush(C(color))) g.FillPolygon(b,Points(f));
    }
    static void Edge(Graphics g,int color,float w,params float[] f)
    {
        using(Pen pen = new Pen(C(color),w))
        {
            pen.LineJoin = LineJoin.Round; pen.StartCap = pen.EndCap = LineCap.Round;
            g.DrawLines(pen,Points(f));
        }
    }
    static void Glow(Graphics g,int first,int last,params float[] f)
    {
        using (GraphicsPath p = new GraphicsPath())
        {
            p.AddPolygon(Points(f));
            using(LinearGradientBrush b = new LinearGradientBrush(p.GetBounds(),C(first),C(last),90f)) g.FillPath(b,p);
        }
    }
    static void Side(Graphics g)
    {
        Fill(g,0x151820, 5,25, 6,77, 3,85, 6,107, 14,103, 15,29);
        Edge(g,0x495361,.7f, 5,39, 5,77, 4,81);
        using(GraphicsPath p=new GraphicsPath())
        {
            p.AddBezier(34.3f,3, 22,3, 7,5, 5,12);
            p.AddBezier(5,12, 2.7f,20, 4,30, 5,35);
            p.AddBezier(5,35, 9,47, 10,67, 5,79);
            p.AddBezier(5,79, 3,85, 3,108, 7,114);
            p.AddBezier(7,114, 10,118, 21,119, 34.3f,119);
            p.CloseFigure();
            using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(2,2,34,119),C(0x771420),C(0xc81423),0f))
            {
                ColorBlend cb = new ColorBlend(7);
                cb.Colors = new Color[] {C(0x54111d),C(0xe52324),C(0xff6752),C(0xe82023),C(0x980921),C(0xf6362e),C(0xe52324)};
                cb.Positions = new float[]{0,.09f,.2f,.31f,.47f,.73f,1};
                b.InterpolationColors=cb; g.FillPath(b,p);
            }
        }
        Fill(g,0x941424, 6,12, 15,6, 25,5, 19,12, 12,14);
        Fill(g,0x161828, 5,15, 9,10, 18,8, 14,15, 6,21);
        Fill(g,0x62303b, 6,19, 9,13, 17,9, 13,15);
        Edge(g,0xfdedd1,1.55f, 6.7f,16, 10,12.4f, 15.5f,10);
        Edge(g,0xb7ddee,.8f, 7,18, 12.7f,14);
        Edge(g,0xff9480,.8f, 19,9, 15,22, 13,33);
        Edge(g,0x9f1621,1, 20,10, 16,26, 16,33);
        Fill(g,0xca1820, 11,18, 6,24, 6,32, 11,30);
        for(int j=0;j<3;j++) Edge(g,0x31121b,1.3f, 6.5f,24+j*2.5f, 10,22+j*2.5f);
        Fill(g,0x2a1420, 8,42, 11,46, 12,62, 9,68);
        Fill(g,0xff4732, 9,44, 14,48, 14,68, 9,76, 11,63);
        Fill(g,0x121720, 12,46, 15,45, 19,57, 19,76, 12,84);
        Fill(g,0x374250, 13,51, 17,58, 18,73, 13,78);
        Fill(g,0x10141e, 14,58, 17,63, 17,74, 14,76);
        Fill(g,0x0c1118, 13,47, 3,42, 3,45, 13,51);
        Glow(g,0xff9682,0xbd0b1b, 1,40, 6,39, 8,43, 6,45, 1,44);
        Edge(g,0x39151e,.8f,1,44, 6,45, 8,43);
        Fill(g,0xe4e4e0, 8,65, 10,59, 9,72, 6,82);
        Fill(g,0x1b1118, 6,82, 11,73, 14,85, 11,96, 8,90);
        Fill(g,0x090d12, 7,82, 11,77, 12,84, 10,91);
        Edge(g,0xff8c73,.85f, 5,85, 7,94, 8,105);
        Fill(g,0xbc1420, 13,83, 20,74, 23,94, 16,105);
        Fill(g,0xff4539, 14,84, 19,78, 21,95, 18,102);
        Fill(g,0x480913, 7,108, 15,111, 27,110, 24,115, 9,114);
        Edge(g,0xff2429,2.4f, 8,110, 13,112, 23,112);
        Edge(g,0xffb39c,.85f, 8,110, 13,112, 23,112);
        Fill(g,0x0c1018, 21,106, 24,106, 24,123, 20,123);
        Edge(g,0x646877,.8f, 24,109, 24,119);
    }
    public static void Draw(Graphics g)
    {
        GraphicsState state=g.Save();
        try
        {
            g.SmoothingMode=SmoothingMode.AntiAlias;
            Glow(g,0x58616e,0x090e16, 3,21, 3,11, 6,6, 16,3, 28,1, 40,1, 52,3, 62,6, 65,11, 65,21);
            Glow(g,0x303844,0x080b10, 6,103, 62,103, 57,119, 49,130, 19,130, 11,119);
            for(int j=0;j<6;j++) Edge(g,0x626975,.8f, 22+j*4.8f,117, 20+j*5.6f,130);
            Side(g);
            GraphicsState mirror=g.Save();
            g.TranslateTransform(68,0);g.ScaleTransform(-1,1);Side(g);g.Restore(mirror);
            Glow(g,0xff594a,0xd81120, 16,7, 24,3.7f, 34,3, 44,3.7f, 52,7, 48,10, 52,34, 16,34, 20,10);
            Edge(g,0xffab89,.85f, 17,6, 25,4, 34,3.5f, 43,4, 51,6);
            Fill(g,0xf6f5ef, 30,3, 34,3, 34,103, 30,103);
            Fill(g,0xffffff, 36,3, 37,3, 37,105, 36,105);
            Fill(g,0xa81520, 19,16, 26,14, 42,14, 49,16, 45,27, 23,27);
            Glow(g,0x363f48,0x080b10, 20,16, 26,15, 42,15, 48,16, 44,24, 24,24);
            Fill(g,0x10131a, 22,17, 46,17, 44,20, 24,20);
            Edge(g,0x6b7681,.75f, 24,22, 44,22);
            Glow(g,0x192331,0x080b11, 11,39, 17,34, 25,32, 34,31, 43,32, 51,34, 57,39, 49,57, 19,57);
            Glow(g,0x516372,0x151e2b, 13,40, 19,35, 28,33, 40,33, 49,35, 55,40, 48,54, 20,54);
            Fill(g,0x222d39, 15,40, 25,35, 45,36, 53,40, 49,46, 40,39, 26,38, 19,47);
            Edge(g,0x0b1017,1.3f, 25,34, 38,38, 47,44);
            Glow(g,0xff725e,0xc10d1c, 19,55, 26,53, 42,53, 49,55, 49,76, 45,81, 23,81, 19,76);
            Fill(g,0xfafaf3, 30,53, 34,53, 34,80, 30,80);
            Fill(g,0xf7f3e6, 36,53, 37,53, 37,80, 36,80);
            Edge(g,0x9d101b,.8f, 20,56, 20,74, 23,77, 45,77, 48,74, 48,56);
            Glow(g,0x191f29,0x090b10, 20,80, 25,77, 43,77, 48,80, 45,100, 40,105, 28,105, 23,100);
            for(int j=0;j<5;j++) Edge(g,0x4b5561,1.4f, 23+j*.65f,81+j*4, 45-j*.65f,81+j*4);
            Edge(g,0x11151d,2.8f, 34,80, 34,101);
            Glow(g,0xf54631,0x91101c, 19,105, 49,105, 43,112, 25,112);
            Fill(g,0xe9e8e2,30,105,34,105,34,112,30,112);
            Edge(g,0xff2a28,1.7f, 31,115, 37,115);
            Glow(g,0x5d6470,0x0b0d14, 3,117, 15,119, 53,119, 65,117, 65,125, 56,127, 12,127, 3,125);
            Edge(g,0x656e79,.8f, 4,125, 17,127, 51,127, 64,125);
            Edge(g,0xef3231,2.1f, 3,116, 3,127);
            Edge(g,0xef3231,2.1f, 65,116, 65,127);
        }
        finally {g.Restore(state);}
    }
}
