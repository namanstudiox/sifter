using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

public partial class Deck {
    bool gallery=true;
    // Stable miniature landscapes. No thumbnails are read during discovery.
    static ImageBrush Cover(string path){
        uint hash=2166136261;
        foreach(char ch in path)hash=unchecked((hash^ch)*16777619);
        var rng=new Random((int)hash);
        string[][] tones={
           new[]{"414969","F5B299","FBE6CA","8C5966","362F47"},
           new[]{"26415D","A7CADD","E5F0EE","497C89","153244"},
           new[]{"6B6594","F3BEC8","F4DADC","90678D","38344F"},
           new[]{"246266","E2D3A5","FCF2CD","43817B","113E47"},
           new[]{"39466E","99A1CB","F1C5A0","596B9A","1E2A49"},
           new[]{"B65D4F","FDC084","FFF1CA","AB5240","522D38"},
           new[]{"203150","567297","CFDAEA","345572","121F39"}
        };
        var palette=tones[rng.Next(tones.Length)];
        Color C(int i)=>(Color)ColorConverter.ConvertFromString("#"+palette[i]);
        var artwork=new DrawingGroup();
        using(var g=artwork.Open()){
            var sky=new LinearGradientBrush(C(0),C(1),90);
            sky.GradientStops.Add(new GradientStop(C(2),.75));
            g.DrawRectangle(sky,null,new Rect(0,0,320,192));
            double sun=rng.Next(82,223),y=rng.Next(52,94),r=rng.Next(12,27);
            var light=new SolidColorBrush(Color.FromArgb(225,255,247,218));
            g.DrawEllipse(new RadialGradientBrush(Color.FromArgb(100,255,228,180),Colors.Transparent),null,new Point(sun,y),r*3,r*3);
            g.DrawEllipse(light,null,new Point(sun,y),r,r);
            for(int j=0;j<18;j++){
                var x=rng.Next(0,320);var h=rng.Next(18,90);
                g.DrawEllipse(new SolidColorBrush(Color.FromArgb((byte)rng.Next(8,42),251,241,227)),null,new Point(x,h),rng.Next(4,36),rng.Next(1,3));
            }
            var water=rng.Next(2)==1;
            for(int layer=0;layer<5;layer++){
                var ridge=new StreamGeometry();
                using(var geo=ridge.Open()){
                    geo.BeginFigure(new Point(0,194),true,true);
                    var phase=rng.NextDouble()*6;
                    for(int x=0;x<=320;x+=2){
                        double distance=Math.Abs(x-sun)/180;
                        double z=108+layer*19-(22+layer*5)*distance+Math.Sin(phase+x*.031)*14+Math.Sin(x*.072+phase)*4+Math.Sin(x*.17+phase)*2+rng.NextDouble()*2;
                        geo.LineTo(new Point(x,z),true,false);
                    }
                    geo.LineTo(new Point(320,194),true,false);
                }
                g.DrawGeometry(new LinearGradientBrush(C(3),C(4),90){Opacity=.25+layer*.18},null,ridge);
                if(water&&layer==2){
                    g.DrawRectangle(new LinearGradientBrush(C(1),C(3),90),null,new Rect(0,128,320,64));
                    for(int i=0;i<46;i++){
                        double line=rng.NextDouble()*56;
                        g.DrawRectangle(light,null,new Rect(sun+rng.Next(-16,16)-line*.1,129+line,rng.Next(2,18),.7));
                    }
                }
            }
            for(int i=0;i<3;i++){
                double x=(sun>154?64:213)+i*14,h=48+rng.Next(0,20);
                var wing=new Pen(new SolidColorBrush(C(4)),1.2);
                g.DrawLine(wing,new Point(x-4,h-2),new Point(x,h));g.DrawLine(wing,new Point(x,h),new Point(x+4,h-2));
            }
        }
        artwork.ClipGeometry=new RectangleGeometry(new Rect(0,0,320,192));
        var result=new ImageBrush(new DrawingImage(artwork)){Stretch=Stretch.UniformToFill};result.Freeze();return result;
    }
    Grid Album(DirectoryInfo dir,string path){
        var layout=new Grid();
        layout.RowDefinitions.Add(new RowDefinition());
        layout.RowDefinitions.Add(new RowDefinition{Height=new GridLength(48)});
        var glass=new Border{CornerRadius=new CornerRadius(16),Background=Cover(path)};
        string glyph=dir.Name.ToLowerInvariant() switch{
            "camera" or "camera roll" or "dcim"=>"\uE722",
            "screenshots"=>"\uE7F4","downloads"=>"\uE896","desktop"=>"\uE770",
            "images" or "pictures" or "photos"=>"\uEB9F", _=>"\uE8B7"
        };
        glass.Child=new Border{CornerRadius=new CornerRadius(10),Background=new SolidColorBrush(Color.FromArgb(95,23,27,36)),Width=32,Height=32,Margin=new Thickness(12),VerticalAlignment=VerticalAlignment.Bottom,HorizontalAlignment=HorizontalAlignment.Left,Child=new TextBlock{FontFamily=new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),Text=glyph,FontSize=16,Foreground=new SolidColorBrush(Color.FromRgb(249,250,252)),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center}};
        layout.Children.Add(glass);
        var caption=new Grid{Margin=new Thickness(0,8,0,0)};
        caption.ColumnDefinitions.Add(new ColumnDefinition());
        caption.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
        var names=new StackPanel();
        names.Children.Add(new TextBlock{Text=dir.Name,FontSize=15,FontWeight=FontWeights.SemiBold,TextTrimming=TextTrimming.CharacterEllipsis});
        string parent=dir.Parent?.Name??"";
        if(parent==Environment.UserName)parent="Home";
        names.Children.Add(new TextBlock{Text=parent,FontSize=13,Opacity=.65,TextTrimming=TextTrimming.CharacterEllipsis});
        caption.Children.Add(names);
        var number=new TextBlock{Text=detected.TryGetValue(path,out int n)?n.ToString("N0"):"",FontSize=14,FontFamily=(FontFamily)FindResource("Mono"),Opacity=.78,Margin=new Thickness(8,4,0,0)};
        Grid.SetColumn(number,1);caption.Children.Add(number);
        Grid.SetRow(caption,1);layout.Children.Add(caption);
        return layout;
    }
    void SetGallery(bool grid){
        gallery=grid;
        GridMode.SetResourceReference(BackgroundProperty,grid?"Tile":"Hover");
        ListMode.SetResourceReference(BackgroundProperty,grid?"Hover":"Tile");
        RefreshFolders();FolderScroll.ScrollToTop();Appear(FolderList);
    }
    static void Lift(CheckBox box){
        var t=new TranslateTransform();box.RenderTransform=t;
        box.MouseEnter+=(_,_)=>Ease(t,TranslateTransform.YProperty,-2,280);
        box.MouseLeave+=(_,_)=>Ease(t,TranslateTransform.YProperty,0,280);
        box.Click+=(_,_)=>{t.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(2,0,TimeSpan.FromMilliseconds(220)){EasingFunction=Spring()});};
    }
}

