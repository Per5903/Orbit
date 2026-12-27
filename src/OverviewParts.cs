using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

partial class Orbit {
    static DrawingImage overviewArt;
    static DrawingImage OverviewPlanet(){
        if(overviewArt!=null)return overviewArt;
        var drawing=new DrawingGroup();
        Point center=new Point(215,109);
        using(var dc=drawing.Open()){
            dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,430,218));
            dc.DrawEllipse(new RadialGradientBrush(Tint("#8859FF",168),Tint("#8859FF",0)),null,center,204,109);
            var fine=new Pen(B("#496F5AB2"),1);
            dc.PushTransform(new RotateTransform(-18,center.X,center.Y));
            dc.DrawEllipse(null,fine,center,189,62);
            dc.DrawEllipse(null,fine,center,167,47);
            var ring=new Pen(new LinearGradientBrush(Tint("#AB8DFF",178),Tint("#F7EDFF",255),8),3.7);
            dc.DrawEllipse(null,ring,center,146,34);
            var planet=new RadialGradientBrush{Center=new Point(.35,.25),GradientOrigin=new Point(.19,.13),RadiusX=.76,RadiusY=.8};
            planet.GradientStops.Add(new GradientStop(Tint("#E5D8FF",255),0));
            planet.GradientStops.Add(new GradientStop(Tint("#AE8AFF",255),.34));
            planet.GradientStops.Add(new GradientStop(Tint("#8053EE",255),.6));
            planet.GradientStops.Add(new GradientStop(Tint("#402887",255),.82));
            planet.GradientStops.Add(new GradientStop(Tint("#201544",255),1));
            dc.DrawEllipse(planet,new Pen(B("#6EB6A6FF"),1),center,78,78);
            dc.PushClip(new RectangleGeometry(new Rect(0,center.Y,430,109)));
            dc.DrawEllipse(null,new Pen(B("#336B4BB5"),5),new Point(center.X,center.Y+5),146,34);
            dc.DrawEllipse(null,ring,center,146,34);
            dc.Pop();
            dc.DrawEllipse(B("#7658D9"),null,new Point(69,109),1.85,1.85);
            dc.DrawEllipse(B("#F7EDFF"),null,new Point(361,109),1.85,1.85);
            dc.DrawEllipse(B("#DDD5FF"),null,new Point(95,76),3.7,3.7);
            dc.DrawEllipse(B(Mint),null,new Point(380,139),8,8);
            dc.DrawEllipse(B(Mint),null,new Point(53,141),4,4);
            dc.Pop();
        }
        overviewArt=new DrawingImage(drawing);overviewArt.Freeze();
        return overviewArt;
    }

    sealed class OverviewChart : Border {
        PointSample[] samples=new PointSample[0];
        readonly TextBlock waiting=T("Собираем данные…",13,Muted);
        readonly Grid axis=new Grid{Width=35,HorizontalAlignment=HorizontalAlignment.Left};
        public readonly TextBlock Duration=T("",12,Muted);
        public OverviewChart(){
            var labels=new Grid();
            waiting.HorizontalAlignment=HorizontalAlignment.Center;
            axis.Visibility=Visibility.Hidden;
            var top=T("100%",11,Muted);top.VerticalAlignment=VerticalAlignment.Top;
            var bottom=T("0%",11,Muted);bottom.VerticalAlignment=VerticalAlignment.Bottom;
            axis.Children.Add(top);axis.Children.Add(bottom);
            labels.Children.Add(axis);labels.Children.Add(waiting);Child=labels;
            ClipToBounds=true;
        }
        public void Update(Queue<PointSample> points){
            if(samples.Length==points.Count&&(samples.Length==0||samples.Last()==points.Last()))return;
            samples=points.ToArray();
            waiting.Visibility=samples.Length<2?Visibility.Visible:Visibility.Collapsed;
            axis.Visibility=samples.Length<2?Visibility.Hidden:Visibility.Visible;
            Duration.Text=samples.Length<2?"":Math.Max(1,Math.Round(samples.Last().seconds-samples[0].seconds))+" с";
            InvalidateVisual();
        }
        protected override void OnRender(DrawingContext dc){
            base.OnRender(dc);
            if(samples.Length<2||ActualWidth<50||ActualHeight<26)return;
            double width=ActualWidth-40,height=ActualHeight-14;
            var grid=new Pen(B("#323644"),1);
            int rows=height<85?2:4;
            for(int i=0;i<=rows;i++){
                double y=7+height*i/rows;
                dc.DrawLine(grid,new Point(35,y),new Point(width+35,y));
            }
            DrawLine(dc,width,height,false);
            DrawLine(dc,width,height,true);
        }
        void DrawLine(DrawingContext dc,double width,double height,bool player){
            string color=player?Mint:Accent;
            var stroke=new Pen(B(color),2){LineJoin=PenLineJoin.Round};
            var curve=new StreamGeometry();
            var point=new Point();
            double start=samples[0].seconds,range=Math.Max(.001,samples.Last().seconds-start);
            using(var path=curve.Open()){
                double prev=Double.NegativeInfinity;
                foreach(var sample in samples){
                    double x=35+width*(sample.seconds-start)/range;
                    double cpu=player?sample.playerCPU:sample.systemCPU;
                    point=new Point(x,7+height*(1-Math.Min(100,Math.Max(0,cpu))/100));
                    if(sample.seconds-prev>6)path.BeginFigure(point,false,false);
                    else path.LineTo(point,true,false);
                    prev=sample.seconds;
                }
            }
            dc.DrawGeometry(null,stroke,curve);
            dc.DrawEllipse(B(color),null,point,3.5,3.5);
        }
    }
}
