using static System.Windows.Visibility;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Input;
using System.Diagnostics;
using System.Globalization;
using System.Text;

public partial class Deck {
    int previewToken;
    void OpenLoupe(){
        ++previewToken;
        LoupeImage.Source=Picture.ImageSource;
        LoupeLabel.Text=Filename.ToolTip+"    ·    "+Location.ToolTip;
        Loupe.Visibility=Visible;
        Loupe.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(165)));
        var zoom=new DoubleAnimation(.94,1,TimeSpan.FromMilliseconds(300)){EasingFunction=Spring()};
        LoupeScale.BeginAnimation(ScaleTransform.ScaleXProperty,zoom);
        LoupeScale.BeginAnimation(ScaleTransform.ScaleYProperty,zoom);
    }
    void DismissLoupe(object sender,MouseButtonEventArgs e){e.Handled=true;CloseLoupe();}
    async void CloseLoupe(){
        if(Loupe.Visibility!=Visible)return;
        int token=++previewToken;
        Loupe.BeginAnimation(OpacityProperty,new DoubleAnimation(0,TimeSpan.FromMilliseconds(120)));
        await Task.Delay(128);
        if(token!=previewToken)return;
        LoupeImage.Source=null;
        Loupe.Visibility=Collapsed;
    }
    bool light;
    string preference="";
    static readonly (string key,string dark,string day)[] palette={
        ("Base","#18191C","#ECEEF1"),("Ink","#F1F2F4","#24272D"),("Sub","#B2B5BE","#5D636F"),
        ("Surface","#242529","#FAFBFC"),("Tile","#36383E","#F7F8FA"),("Hover","#13F5F6FB","#10222A36"),
        ("Glass","#992A2C31","#BBF9FAFC"),("Line","#1BF1F4FC","#1C202633"),("Dim","#7AF1F4FC","#75202633"),
        ("Edge","#38F0F3FE","#2919212F"),("Mint","#94E5BB","#82D9AD"),("Green","#94E5BB","#14704F"),
        ("Red","#FF999C","#B8404D"),("SoftRed","#35EC727C","#FBE3E6")
    };
    void Palette(bool day){
        light=day;
        foreach(var (key,dark,bright) in palette){
            var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString(day?bright:dark));
            b.Freeze();Resources[key]=b;
        }
        Resources["Wash"]=new RadialGradientBrush(day?Color.FromArgb(44,250,251,253):Color.FromArgb(32,115,124,140),Colors.Transparent){RadiusX=.7,RadiusY=.75};
        Theme.Content=day?"\uE708":"\uE706";
        Theme.ToolTip=day?"Switch to dark mode":"Switch to light mode";
    }
    void SetupDesign(string root){
        preference=Path.Combine(root,"appearance.txt");
        Palette(File.Exists(preference)&&File.ReadAllText(preference)=="light");
        Theme.Click+=(_,_)=>{
            Palette(!light);
            Shell.BeginAnimation(OpacityProperty,new DoubleAnimation(.72,1,TimeSpan.FromMilliseconds(220)){EasingFunction=Spring()});
            try{Directory.CreateDirectory(root);File.WriteAllText(preference,light?"light":"dark");}
            catch(IOException){Theme.ToolTip="Theme changed for this session only";}
            catch(UnauthorizedAccessException){Theme.ToolTip="Theme changed for this session only";}
        };
        ChooseEmpty.Click+=(_,_)=>OpenFolders();
        EndUndo.Click+=async (_,_)=>await Back();

        void Bind(DependencyObject o){
            if(o is Button b){
                var z=new ScaleTransform();var t=new TranslateTransform();
                b.RenderTransformOrigin=new Point(.5,.5);
                b.RenderTransform=new TransformGroup{Children={z,t}};
                void Animate(){
                    var scale=b.IsPressed?.91:b.IsMouseOver?1.035:1;
                    Ease(z,ScaleTransform.ScaleXProperty,scale,260);
                    Ease(z,ScaleTransform.ScaleYProperty,scale,260);
                    Ease(t,TranslateTransform.YProperty,b.IsPressed?1:b.IsMouseOver?-2:0,260);
                }
                b.MouseEnter+=(_,_)=>Animate();b.MouseLeave+=(_,_)=>Animate();
                b.IsEnabledChanged+=(_,_)=>Animate();
                b.AddHandler(Mouse.PreviewMouseDownEvent,new MouseButtonEventHandler((_,_)=>Dispatcher.InvokeAsync(Animate)));
                b.AddHandler(Mouse.PreviewMouseUpEvent,new MouseButtonEventHandler((_,_)=>Dispatcher.InvokeAsync(Animate)));
            }
            foreach(object child in LogicalTreeHelper.GetChildren(o))if(child is DependencyObject dep)Bind(dep);
        }
        Bind(Shell);
    }
    static BackEase Spring()=>new(){Amplitude=.48,EasingMode=EasingMode.EaseOut};
    static void Ease(Animatable target,DependencyProperty property,double to,double ms,IEasingFunction? curve=null){
        target.BeginAnimation(property,new DoubleAnimation(to,TimeSpan.FromMilliseconds(ms)){EasingFunction=curve??Spring()});
    }
    static void Appear(FrameworkElement view){
        view.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(240)){EasingFunction=Spring()});
        var t=new TranslateTransform(0,8);view.RenderTransform=t;
        Ease(t,TranslateTransform.YProperty,0,320);
    }
    static string TrackText(string value){
        var items=StringInfo.GetTextElementEnumerator(value.ToUpperInvariant());
        var result=new StringBuilder();
        while(items.MoveNext()){
            if(result.Length>0)result.Append('\u200A');
            result.Append(items.GetTextElement());
        }
        return result.ToString();
    }
    void LoadingState(bool scan){
        Progress.Visibility=Metadata.Visibility=Card.Visibility=Finish.Visibility=Dock.Visibility=EndUndo.Visibility=Collapsed;
        Loading.Visibility=Visible;
        LoadText.Text=TrackText(scan?"Finding photos…":"Opening photo…");
        Sweep.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(-1,1,TimeSpan.FromMilliseconds(1350)){RepeatBehavior=RepeatBehavior.Forever});
        Appear(Loading);
    }
    // Render the defocused backdrop once at thumbnail resolution, before stretching.
    void Backdrop(){
        if(!active||Picture.ImageSource is not {} image){Ambient.Source=null;return;}
        var thumbnail=new System.Windows.Controls.Image{
            Source=image,Stretch=Stretch.UniformToFill,
            Effect=new System.Windows.Media.Effects.BlurEffect{Radius=12}
        };
        thumbnail.Measure(new Size(72,56));thumbnail.Arrange(new Rect(-12,-12,72,56));
        var result=new System.Windows.Media.Imaging.RenderTargetBitmap(48,32,96,96,PixelFormats.Pbgra32);
        result.Render(thumbnail);result.Freeze();
        Ambient.Source=result;
    }
    void Present(){
        Sweep.BeginAnimation(TranslateTransform.XProperty,null);
        Loading.Visibility=Collapsed;
        bool done=!active && kept+deleted>0;
        Progress.Visibility=Metadata.Visibility=Card.Visibility=Dock.Visibility=active?Visible:Collapsed;
        EndUndo.Visibility=done&&last!=null?Visible:Collapsed;
        Finish.Visibility=active?Collapsed:Visible;
        if(!active){
            Symbol.Text=done?"\uE930":"\uEB9F";
            Headline.Text=done?"All sorted":"You’re all caught up";
            Stats.Text=done?(kept+deleted==1?"One photo reviewed":$"{kept+deleted:N0} photos reviewed"):"No new photos in these folders.";
            if(index>kept+deleted) Stats.Text=$"{index-kept-deleted:N0} files couldn’t be previewed.";
            FinalKept.Text=kept.ToString("N0");FinalDeleted.Text=deleted.ToString("N0");
            Again.Visibility=Results.Visibility=done?Visible:Collapsed;
            ChooseEmpty.Visibility=done?Collapsed:Visible;
            Review.Content=deleted>0?"View deleted":"Choose folders";
            Review.ToolTip=deleted>0?"Open Windows Recycle Bin":"Change the folders to sort";
            Restart.Content=deck.Count==deleted?"Choose folders":"Start again";
            Appear(Finish);
        }else{
            Counter.Text=(index+1).ToString("N0");
            Total.Text="/ "+deck.Count.ToString("N0");
            NDeleted.FontSize=NKept.FontSize=deck.Count>=10000?14:20;
            Counter.FontSize=deck.Count>9999?22:32;
            NKept.Text=kept.ToString("N0");NDeleted.Text=deleted.ToString("N0");
            Appear(Metadata);
        }
        Backdrop();
        if(library.Skipped.Count>0){
            Notice.Text=$"{library.Skipped.Count} protected or unavailable folder(s) skipped. Hover for paths.";
            Notice.ToolTip=string.Join(Environment.NewLine,library.Skipped);
        }
    }
    double velocity,previousX;
    long previousTime;
    void Pointer(double x,double y){
        long now=Stopwatch.GetTimestamp();
        double dt=Stopwatch.GetElapsedTime(previousTime,now).TotalMilliseconds;
        if(dt>0)velocity=dt>110?0:velocity*.45+.55*(x-previousX)/dt;
        previousX=x;previousTime=now;
        Drag(x,y*.28);
    }
    void Feedback(double sign,double strength){
        bool yes=sign>0;
        var color=(SolidColorBrush)Resources[yes?"Green":"Red"];
        var glow=(SolidColorBrush)Resources[yes?"Mint":"Red"];
        if(Intent.Text!=(yes?"Keep":"Delete")||Intent.Foreground!=glow){
            Intent.Text=yes?"Keep":"Delete";Intent.Foreground=glow;
            Glow.Color=glow.Color;Tint.BorderBrush=color;
        }
        Halo.Opacity=Tint.Opacity=Badge.Opacity=strength;
    }
    void Drag(double x,double y=0){
        foreach(var (t,p) in new (Animatable,DependencyProperty)[]{(Shift,TranslateTransform.XProperty),(Shift,TranslateTransform.YProperty),(Tilt,RotateTransform.AngleProperty),(Zoom,ScaleTransform.ScaleXProperty),(Zoom,ScaleTransform.ScaleYProperty)})
            if(t.HasAnimatedProperties)t.BeginAnimation(p,null);
        double amount=Math.Min(1,Math.Abs(x)/Threshold);
        Shift.X=x;Shift.Y=y;Tilt.Angle=Math.Clamp(.022*x,-10,10);
        Zoom.ScaleX=Zoom.ScaleY=1-.035*amount;
        foreach(var panel in new FrameworkElement[]{Badge,Halo,Tint})if(panel.HasAnimatedProperties)panel.BeginAnimation(OpacityProperty,null);
        Feedback(x,amount);
    }
    async Task Motion(double target,bool spring=false){
        if(!spring){
            Feedback(target,1);
            var button=target>0?Keep:Remove;
            var pulse=new DoubleAnimation(1,.84,TimeSpan.FromMilliseconds(84)){AutoReverse=true,EasingFunction=Spring(),FillBehavior=FillBehavior.Stop};
            if(button.RenderTransform is TransformGroup group && group.Children[0] is ScaleTransform s){
                s.BeginAnimation(ScaleTransform.ScaleXProperty,pulse);
                s.BeginAnimation(ScaleTransform.ScaleYProperty,pulse);
            }
            if(target<0)Shift.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(Shift.Y-2,Shift.Y+2,TimeSpan.FromMilliseconds(32)){AutoReverse=true,RepeatBehavior=new RepeatBehavior(2),FillBehavior=FillBehavior.Stop});
            if(Math.Abs(Shift.X)<Threshold)await Task.Delay(116);
        }else foreach(var b in new FrameworkElement[]{Badge,Halo,Tint})b.BeginAnimation(OpacityProperty,new DoubleAnimation(0,TimeSpan.FromMilliseconds(144)));
        double v=Stopwatch.GetElapsedTime(previousTime).TotalMilliseconds>140?0:Math.Max(0,velocity*Math.Sign(target));
        double ms=spring?328:Math.Clamp(270-44*v,150,270);
        IEasingFunction curve=spring?Spring():new PowerEase{Power=Math.Clamp(2.1-v*.5,1,2.1),EasingMode=EasingMode.EaseIn};
        Ease(Shift,TranslateTransform.XProperty,target,ms,curve);
        if(spring)Ease(Shift,TranslateTransform.YProperty,0,ms);
        Ease(Tilt,RotateTransform.AngleProperty,Math.Sign(target)*14,ms,curve);
        Ease(Zoom,ScaleTransform.ScaleXProperty,spring?1:.93,ms,curve);
        Ease(Zoom,ScaleTransform.ScaleYProperty,spring?1:.93,ms,curve);
        await Task.Delay((int)ms);
    }
}





