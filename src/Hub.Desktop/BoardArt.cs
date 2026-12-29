using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace Hub.Desktop;

// Isometric circuit traces are drawn at the current display scale.
internal sealed class BoardArt : Control
{
    public override void Render(DrawingContext ctx)
    {
        base.Render(ctx);
        double cx=Bounds.Width-175, cy=Bounds.Height/2+2;
        Point P(double x,double y,double z=0) => new(cx+x-y,cy+(x+y)*0.47-z);
        static SolidColorBrush B(string hex)=>new(Color.Parse(hex));
        void Line(Point a,Point b,string ink,double w=1)=>ctx.DrawLine(new Pen(B(ink),w),a,b);
        void Poly(string fill,params Point[] points)
        {
            var path = new StreamGeometry();
            using(var g=path.Open()){
                g.BeginFigure(points[0],true);
                foreach(var p in points.Skip(1)) g.LineTo(p);
                g.EndFigure(true);
            }
            ctx.DrawGeometry(B(fill),null,path);
        }
        for(int i=-12;i<12;i++) for(int j=-12;j<12;j++)
            ctx.DrawEllipse(B("#446D98FF"),null,P(i*15,j*15),1,1);
        foreach(int dir in new[]{1,-1}) for(int k=-4;k<=4;k++)
        {
            var a=P(dir*55,k*11,-19);
            var b=P(dir*(80+Math.Abs(k)*7),k*11,-19);
            var c=P(dir*(80+Math.Abs(k)*7),k*18,-19);
            var d=P(dir*(155+Math.Abs(k)*6),k*18,-19);
            string color=k%3==0?"#9996E3FF":"#526891EA";
            Line(a,b,color);Line(b,c,color);Line(c,d,color);
            ctx.DrawEllipse(B(color),null,d,2,2);
            Line(P(k*11,dir*55,-19),P(k*11,dir*140,-19),color);
        }
        void Layer(int n,int z,int height,string top,string west,string east,string edge)
        {
            Point a=P(-n,-n,z),b=P(n,-n,z),c=P(n,n,z),d=P(-n,n,z);
            Point e=P(n,n,z-height);
            Poly(west,d,c,e,P(-n,n,z-height)); Poly(east,b,c,e,P(n,-n,z-height));
            Poly(top,a,b,c,d);
            Line(a,b,edge);Line(b,c,edge);Line(c,d,edge);Line(d,a,edge);
        }
        Layer(59,-16,7,"#304D9E","#142775","#16367D","#6291FA");
        Layer(51,-3,6,"#4A71E5","#2243B3","#3269E0","#80E4FF");
        for(int k=-38;k<=38;k+=8)
        {
            Line(P(k,44,8),P(k,52,5),"#93F2FF",3);
            Line(P(44,k,8),P(52,k,5),"#B2E9FF",3);
        }
        Layer(43,18,12,"#4267E4","#1C3599","#3963CF","#A7CCFF");
        Layer(36,22,4,"#85A4FF","#4270EB","#79ADFF","#BEEEFF");
        foreach(int i in new[]{-12,12}) Line(P(i,-14,23),P(i,14,23),"#F4FAFF",6);
        Line(P(-13,2,23),P(13,-2,23),"#F4FAFF",6);
    }
}
