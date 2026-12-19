using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Diagnostics;
using Microsoft.Win32;
using static System.Windows.Visibility;

public partial class Deck:Window {
    [STAThread] public static void Main(string[] args){
        using var mutex=new Mutex(true,@"Local\SifterDesktop",out bool first);
        if(!first && args.Length==0){MessageBox.Show("Sifter is already open. Close the current window before opening another copy.","Sifter",MessageBoxButton.OK,MessageBoxImage.Information);return;}
        Timeline.DesiredFrameRateProperty.OverrideMetadata(typeof(Timeline),new FrameworkPropertyMetadata(144));
        new Application().Run(new Deck(args));
    }
    bool immersive;
    WindowState prior;
    void ToggleFull(){
        immersive=!immersive;
        if(immersive){
            prior=WindowState;WindowState=WindowState.Normal;
            WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;WindowState=WindowState.Maximized;
        }else{
            WindowState=WindowState.Normal;ResizeMode=ResizeMode.CanResize;
            WindowStyle=WindowStyle.SingleBorderWindow;WindowState=prior;
        }
        Appear(Viewer);
    }
    readonly Library library;
    List<Photo> deck=new();
    int kept,deleted,index;
    record Choice(Photo Item,string? BinPath,bool WasSaved,int Index);
    Choice? last;
    bool busy=true;
    Point? origin;
    bool active=>index<deck.Count;
    public Deck(string[] args){
        InitializeComponent();
        Min.Click+=(_,_)=>WindowState=WindowState.Minimized;
        Max.Click+=(_,_)=>{if(immersive)ToggleFull();else WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;};
        Exit.Click+=(_,_)=>Close();
        StateChanged+=(_,_)=>{
            bool full=WindowState==WindowState.Maximized;
            Shell.Margin=new Thickness(full?8:0);
            Max.Content=full?"\uE923":"\uE922";
            Max.ToolTip=full?"Restore":"Maximize";
        };
        Track.SizeChanged+=(_,_)=>Fit();
        var test=args.Length==3&&args[0]=="--smoke";
        bool review=false;
#if REVIEW
        review=args.Contains("--review");
#endif
        if(review||test){WindowStartupLocation=WindowStartupLocation.Manual;Left=-4000;Top=0;ShowActivated=false;ShowInTaskbar=false;}
        string root=test||review?Path.Combine(Path.GetTempPath(),"Sifter-"+Guid.NewGuid()):Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Sifter");
        library=new(root,test||review);
        SetupDesign(root);
        SetupFolders();
        Picker.Visibility=Collapsed;
        Folders.Visibility=Dock.Visibility=Collapsed;
        Keep.Click+=async (_,_)=>await Choose(true);
        Remove.Click+=async (_,_)=>await Choose(false);
        Undo.Click+=async (_,_)=>await Back();
        Review.Click+=(_,_)=>{if(deleted>0)Process.Start("explorer.exe","shell:RecycleBinFolder");else OpenFolders();};
        Restart.Click+=async (_,_)=>{
            if(busy)return;
            if(deck.Count==deleted){OpenFolders();return;}
            deck=deck.Where(p=>File.Exists(p.Path)).ToList();
            index=kept=deleted=0;last=null;
            await ShowNext();
        };
        PreviewKeyUp+=(_,e)=>{if(e.Key==Key.Space && Loupe.Visibility==Visible){e.Handled=true;CloseLoupe();}};
        Deactivated+=(_,_)=>CloseLoupe();
        PreviewKeyDown+=async (_,e)=>{
            if(Loupe.Visibility==Visible){if(e.Key==Key.Escape)CloseLoupe();if(e.Key!=Key.F4)e.Handled=true;return;}
            if(e.Key==Key.Space && !editing && active && !busy && origin==null && Keyboard.Modifiers==ModifierKeys.None){
                e.Handled=true;
                if(!e.IsRepeat)OpenLoupe();
                return;
            }
            if(e.Key==Key.F11){e.Handled=true; ToggleFull();return;}
            if(e.Key==Key.Escape&&immersive){ToggleFull();return;}
            if(editing)return;
            if(e.Key is not (Key.Z or Key.Left or Key.Right))return;
            e.Handled=true;
            if(busy||e.IsRepeat||origin!=null||Keyboard.Modifiers!=ModifierKeys.None)return;
            if(e.Key==Key.Z)await Back();else await Choose(e.Key==Key.Right);
        };
        Card.MouseLeftButtonDown+=(_,e)=>{
            if(!busy&&active){previousX=velocity=0;previousTime=Stopwatch.GetTimestamp();origin=e.GetPosition(Stage);Card.CaptureMouse();}
        };
        Card.MouseMove+=(_,e)=>{
            if(origin is Point start){var diff=e.GetPosition(Stage)-start;Pointer(diff.X,diff.Y);}
        };
        Card.MouseLeftButtonUp+=async (_,e)=>{
            if(origin is not Point start)return;
            origin=null;Card.ReleaseMouseCapture();
            await Release(e.GetPosition(Stage).X-start.X);
        };
        Card.LostMouseCapture+=(_,_)=>{if(origin!=null){origin=null;Drag(0);}};
        Stage.SizeChanged+=(_,_)=>Fit();
        Closing+=(_,e)=>{if(busy&&last!=null)e.Cancel=true;};
        Lock(true);
        Loaded+=async (_,_)=>{
            try{
#if REVIEW
                if(review){if(args.Contains("--shoot"))await Shoot(root);else await CaptureReview(root);return;}
#endif
                if(test){
                    Directory.CreateDirectory(root);
                    for(int i=1;i<=2;i++)File.Copy(args[i],Path.Combine(root,i+Path.GetExtension(args[i])));
                }
                library.Load();
                library.ReadFolders();
                if(test)library.SaveFolders(new[]{root});
                if(library.Folders.Count==0){OpenFolders();return;}
                Dismiss();
                await Rescan();
                if(test)await Smoke(root);
            }catch(Exception ex){
                if(test||review){File.AppendAllText("smoke.log",ex.ToString());Application.Current.Shutdown(1);}
                else {Headline.Text="Couldn’t load photos"; Notice.Text=ex.Message;}
            }
        };
    }
    void Lock(bool value){
        busy=value;
        Folders.IsEnabled=!busy;
        EndUndo.IsEnabled=Undo.IsEnabled=!busy&&last!=null;
        Keep.IsHitTestVisible=Remove.IsHitTestVisible=!busy&&active;
        Keep.Focusable=Remove.Focusable=!busy&&active;
        Keep.Visibility=Remove.Visibility=active?Visible:Collapsed;
        Restart.IsEnabled=!busy&&!active;
    }
    void Fit(){
        Fill.Width=deck.Count==0?0:Track.ActualWidth*Math.Min(index+1,deck.Count)/deck.Count;
        if(Picture.ImageSource is not {} img)return;
        double scale=Math.Min(Stage.ActualWidth/img.Width,Stage.ActualHeight/img.Height);
        Card.Width=img.Width*scale;Card.Height=img.Height*scale;
    }
    Photo? queued;
    Task<System.Windows.Media.Imaging.BitmapSource?>? preload;
    Task<System.Windows.Media.Imaging.BitmapSource?> ReadPreview(Photo photo)=>Task.Run(()=>{
        try{return library.InScope(photo)?Library.Preview(photo):null;}
        catch(Exception){return null;}
    });
    async Task ShowNext(){
        Lock(true);
        Card.Visibility=Collapsed;
        Notice.Text="";
        while(active){
            var p=deck[index];
            var next=queued==p && preload!=null?preload:ReadPreview(p);
            if(!next.IsCompleted && await Task.WhenAny(next,Task.Delay(100))!=next && Loading.Visibility!=Visible)LoadingState(false);
            var image=await next;
            if(image==null){index++;continue;}
            Picture.ImageSource=image;
            Filename.ToolTip=Path.GetFileName(p.Path);
            Filename.Text=TrackText(Path.GetFileName(p.Path));
            Location.ToolTip=Path.GetDirectoryName(p.Path);
            Location.Text=TrackText(new DateTime(p.Modified,DateTimeKind.Utc).ToLocalTime().ToString("MMM d, yyyy")+"   ·   "+new DirectoryInfo(Path.GetDirectoryName(p.Path)!).Name);
            break;
        }
        queued=index+1<deck.Count?deck[index+1]:null;
        preload=queued!=null?ReadPreview(queued):null;
        Drag(0);Present();Fit();
        if(active){
            var enter=new DoubleAnimation(.956,1,TimeSpan.FromMilliseconds(340)){EasingFunction=Spring()};
            Zoom.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleXProperty,enter);
            Zoom.BeginAnimation(System.Windows.Media.ScaleTransform.ScaleYProperty,enter);
            Card.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(192)));
        }
        Lock(false);
    }
    double Threshold=>Math.Max(1,Math.Min(115,Stage.ActualWidth*.16));
    async Task Release(double dx){
        if(Math.Abs(dx)>=Threshold)await Choose(dx>0);
        else{Lock(true);await Motion(0,true);Drag(0);Lock(false);}
    }
    async Task Choose(bool keep){
        if(busy||!active||origin!=null)return;
        Lock(true);
        var p=deck[index];
        try{
            await Motion((keep?1:-1)*ActualWidth);
            if(!library.InScope(p))throw new IOException("This file changed. Reopen Sifter to refresh.");
            bool saved=library.Saved(p);
            string? bin=null;
            if(keep){library.Save(p,true);kept++;}
            else{
                if(!library.CanRecycle(p))throw new IOException("Protected folder or file. Keep this image or reopen Sifter to rescan.");
                bin=Bin.Send(p.Path);deleted++;
            }
            last=new(p,bin,saved,index++);
            await ShowNext();
        }catch(Exception ex){Drag(0);Notice.Text=ex.Message;Lock(false);}
    }
    async Task Back(){
        if(busy||last is not {} choice||origin!=null)return;
        Lock(true);
        try{
            if(choice.BinPath is string path){await Bin.Restore(path,choice.Item.Path);deleted--;}
            else{library.Save(choice.Item,choice.WasSaved);kept--;}
            index=choice.Index;last=null;
            await ShowNext();
        }catch(Exception ex){Notice.Text=ex.Message;Lock(false);}
    }
    async Task Smoke(string root){
        void Check(bool ok,string name){
            File.AppendAllText("smoke.log",$"{name} {ok} {Counter.Text} {kept} kept {deleted} deleted {Notice.Text} {root}\n");
            if(!ok)throw new Exception(name);
        }
        Check(deck.Count==2&&index==0&&Picture.ImageSource!=null,"scan");
        OpenLoupe();
        Check(Loupe.Visibility==Visible && LoupeImage.Source==Picture.ImageSource,"focus preview");
        CloseLoupe();await Task.Delay(220);
        Check(Loupe.Visibility==Collapsed && index==0 && kept+deleted==0,"focus preserves deck");
        OpenFolders();
        Check(editing && FolderList.Children.Count==1 && Viewer.Visibility==Collapsed,"folder manager");
        SetGallery(false);
        Check(((System.Windows.Controls.CheckBox)FolderList.Children[0]).IsChecked==true,"list keeps selection");
        SetGallery(true);
        Check(((System.Windows.Controls.CheckBox)FolderList.Children[0]).IsChecked==true,"gallery keeps selection");
        Filter.Text="unmatched-search-term";
        Check(FolderList.Children.Count==0 && draft.Count==1,"search preserves picks");
        Filter.Clear();
        ((System.Windows.Controls.RadioButton)LibraryNav.Children[1]).IsChecked=true;
        Check(FolderList.Children.Count==1 && ((System.Windows.Controls.CheckBox)FolderList.Children[0]).IsChecked==true,"selected view");
        Dismiss();
        foreach(string folder in new[]{@"freefall-main\assets",@"freefall-main\.venv\Lib\site-packages",@"Chemistry_files",@"Codex\work\demo\screenshots",@"Photos\assets",@"Photos\App",@"LightCraft Library\thumbs"}){
            var dir=Directory.CreateDirectory(Path.Combine(root,folder));
            File.Copy(deck[0].Path,Path.Combine(dir.FullName,"picture.jpg"));
            if(dir.Name=="App")File.WriteAllText(Path.Combine(dir.FullName,"package.json"),"{}");
        }
        var camera=Directory.CreateDirectory(Path.Combine(root,"Camera Roll"));
        var sample=Path.Combine(camera.FullName,"IMG_2026.jpg");
        File.Copy(deck[0].Path,sample);
        File.Copy(deck[0].Path,Path.Combine(camera.FullName,"logo.png"));
        var probe=new Library(root,true);
        var suggestions=probe.Discover(CancellationToken.None);
        Check(suggestions.Count==2 && suggestions[root]==2 && suggestions[camera.FullName]==1,"discovery excludes projects and logos");
        Check(probe.Scan().Count==0,"default empty");
        probe.SaveFolders(new[]{root});
        Check(probe.Scan().Count==2 && !probe.CanRecycle(Photo.Read(sample)),"no subfolders");
        probe.SaveFolders(new[]{root,camera.FullName});
        probe=new Library(root,true);probe.ReadFolders();
        var candidates=probe.Scan();
        Check(candidates.Count==3 && probe.CanRecycle(Photo.Read(sample)),"protected folders");
        File.WriteAllText(Path.Combine(camera.FullName,"project.godot"),"");
        Check(!probe.CanRecycle(Photo.Read(sample)),"pre-delete protection");
        probe.SaveFolders(new[]{root});
        Check(!probe.CanRecycle(Photo.Read(sample))&&probe.Scan().Count==2,"removed folder");
        Width=MinWidth; Height=MinHeight;
        await Task.Delay(400);
        Check(Stage.ActualHeight>160 && Counter.ActualWidth>0 && Keep.ActualWidth+Remove.ActualWidth+Undo.ActualWidth+30<ActualWidth,"compact");
        Drag(150);Check(Badge.Opacity==1 && Intent.Text=="Keep","gesture");
        Drag(35);await Release(35);Check(index==0&&Shift.X==0,"spring");
        Drag(150);await Release(150);
        var reload=new Library(root,true);reload.Load();reload.ReadFolders();
        Check(kept==1&&reload.Scan().Count==1,"keep");
        await Back();Check(index==0&&kept==0,"undo keep");
        await Choose(true);
        var p=deck[1];
        byte[] before=File.ReadAllBytes(p.Path);
        Drag(-160);await Release(-160);
        Check(!File.Exists(p.Path)&&deleted==1&&Finish.Visibility==Visible&&kept==1,"delete and summary");
        await Back();
        Check(deleted==0&&index==1&&File.ReadAllBytes(p.Path).SequenceEqual(before),"restore");
        await Choose(true);
        Check(FinalKept.Text=="2"&&FinalDeleted.Text=="0","finish");
        Application.Current.Shutdown();
    }
}


















