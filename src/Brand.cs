using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

partial class Orbit {
    // All mark coordinates share a 64 by 64 viewbox, including the executable icons.
    internal static DrawingImage OrbitMark(bool small) {
        var artwork=new DrawingGroup();
        using(var dc=artwork.Open()){
            dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,64,64));
            var outer=new LinearGradientBrush(Color.FromRgb(218,207,255),Color.FromRgb(117,81,238),62);
            outer.GradientStops.Add(new GradientStop(Color.FromRgb(170,143,255),.54));
            var sweep=new LinearGradientBrush(Color.FromRgb(156,127,255),Color.FromRgb(243,239,255),-35);
            dc.DrawGeometry(outer,null,Geometry.Parse("M 9,46 A 26,26 0 0 1 43,9 L 36,18 A 15.6,15.6 0 0 0 19,42 Z"));
            dc.DrawGeometry(outer,null,Geometry.Parse("M 56,21 A 26,26 0 0 1 18,55 L 29,48 A 15.6,15.6 0 0 0 46,26 Z"));
            dc.DrawGeometry(sweep,null,Geometry.Parse("M 13,29 C 5,41 2,51 18,44 C 29,39 41,28 49,19 C 41,36 19,55 6,55 C -3,55 -1,41 13,29 Z"));
            double radius=small?8:7;
            dc.DrawEllipse(B("#66DFC1"),null,new Point(54,10),radius,radius);
        }
        var image=new DrawingImage(artwork);
        image.Freeze();
        return image;
    }
    static DrawingImage OrbitLetters(){
        var letters=new DrawingGroup();
        using(var dc=letters.Open()){
            dc.DrawGeometry(B(White),null,Geometry.Parse(
                "M 10,2 A 10,10 0 1 1 9.99,2 Z M 10,5.6 A 6.1,6.4 0 1 1 9.99,5.6 Z "+
                "M 22.8,7.3 H 26.4 V 9.8 Q 27.8,6.9 31.7,7 V 10.8 Q 26.6,10.3 26.6,15.7 V 21.7 H 22.8 Z "+
                "M 34,1 H 37.7 V 9 Q 39.2,7 42.2,7 C 51.2,7 51.2,22 42.2,22 Q 39.2,22 37.6,20 V 21.7 H 34 Z "+
                "M 41.5,10.3 A 3.9,4.2 0 1 0 41.51,10.3 Z "+
                "M 51.7,7.3 H 55.4 V 21.7 H 51.7 Z M 53.55,0.5 A 2.2,2.2 0 1 1 53.54,0.5 Z "+
                "M 60,3.2 H 63.8 V 7.3 H 67.5 V 10.5 H 63.8 V 16.7 Q 63.8,19.5 67.5,18.3 V 21.5 Q 60,23.5 60,17 V 10.5 H 57.8 V 7.3 H 60 Z"));
        }
        var image=new DrawingImage(letters);
        image.Freeze();
        return image;
    }
    FrameworkElement Brand(){
        var mark=new Image{Source=OrbitMark(false),Width=40,Height=40};
        var label=new Image{Source=OrbitLetters(),Width=64,VerticalAlignment=VerticalAlignment.Center};
        var version=Box(T("1.13 β5",11,"#D0C2FF",true),"#302844",0,6);
        version.Padding=new Thickness(6,2,6,3);version.VerticalAlignment=VerticalAlignment.Center;
        var brand=Row(mark,label,version);
        System.Windows.Automation.AutomationProperties.SetName(brand,"Orbit 1.13 beta 4");
        return brand;
    }
}
