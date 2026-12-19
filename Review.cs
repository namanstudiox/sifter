using System.Windows.Documents;
#if REVIEW
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static System.Windows.Visibility;
public partial class Deck {
    async Task CaptureReview(string root){
        var album=Directory.CreateDirectory(Path.Combine(root,"Camera Roll"));
        var file=Path.Combine(album.FullName,"IMG_0482.jpg");
        File.Copy(@"C:\Windows\Web\Screen\img101.jpg",file);
        var output=Directory.CreateDirectory("Review").FullName;
        void Note(string message)=>File.AppendAllText(Path.Combine(output,"checks.txt"),message+"\n");
        Note("Start "+DateTime.Now+" tier "+(RenderCapability.Tier>>16)+" scale "+VisualTreeHelper.GetDpi(Shell).DpiScaleX);
        library.SaveFolders(new[]{album.FullName});
        var photo=library.Scan().Single();
        Dismiss();
        void Example(){
            deck=Enumerable.Repeat(photo,48).ToList();
            index=11;kept=8;deleted=3;
            last=new(photo,null,false,10);
        }
        Example();await ShowNext();
        await Task.Delay(600);
        var times=new List<double>();
        var watch=Stopwatch.StartNew();
        TimeSpan previous=TimeSpan.Zero;
        void Measure(object? sender,EventArgs e){
            var stamp=((RenderingEventArgs)e).RenderingTime;
            if(previous==stamp)return;
            previous=stamp;
            double t=watch.Elapsed.TotalMilliseconds;
            times.Add(t);
            Drag(Math.Sin(t*.006)*116,Math.Sin(t*.003)*10);
        }
        CompositionTarget.Rendering+=Measure;
        await Task.Delay(2200);
        CompositionTarget.Rendering-=Measure;
        var intervals=times.Skip(1).Select((v,i)=>v-times[i]).OrderBy(v=>v).ToList();
        if(intervals.Count>0)Note($"Drag {intervals.Count*1000/intervals.Sum():F1} fps, median {intervals[intervals.Count/2]:F2}ms, p95 {intervals[(int)(intervals.Count*.95)]:F2}ms");
        if(Environment.GetCommandLineArgs().Contains("--bench")){Application.Current.Shutdown();return;}
        Drag(0);
        Width=SystemParameters.PrimaryScreenWidth;Height=SystemParameters.PrimaryScreenHeight;await Task.Delay(400);
        Note($"Full screen {ActualWidth} x {ActualHeight}, stage {Stage.ActualWidth} x {Stage.ActualHeight}");
        Width=1120;Height=820;await Task.Delay(300);
        var native=VisualTreeHelper.GetDpi(Shell).DpiScaleX;
        Note($"Native scale {native}");
        {
            double scale=VisualTreeHelper.GetDpi(Shell).DpiScaleX;
            Note($"Testing {scale}");
            async Task Shot(string name,int w=1120,int h=820){
                Width=w;Height=h;
                void Layout(){

                    Shell.UpdateLayout();
                }
                Layout();await Task.Delay(410);Layout();Fit();Layout();
                double x=Shell.ActualWidth,y=Shell.ActualHeight;
                var bmp=new RenderTargetBitmap((int)Math.Round(x*scale),(int)Math.Round(y*scale),96*scale,96*scale,PixelFormats.Pbgra32);
                bmp.Render(Shell);
                var enc=new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(bmp));
                using var dest=File.Create(Path.Combine(output,$"{name}-{scale*100:F0}.png"));
                enc.Save(dest);
                if(Finish.Visibility==Visible && Finish.ActualHeight>Stage.ActualHeight+1)Note($"Overflow {name} {Stage.ActualHeight} / {Finish.ActualHeight}");
            }
            foreach(var mode in new[]{"Dark","Light"}){
                Palette(mode=="Light");

                Example();
                LoadingState(true);await Shot(mode+"-Scanning");
                await ShowNext();if(!active)throw new Exception("Missing photo");await Shot(mode+"-Swiping");
                if(mode=="Dark"){
                    Drag(122);await Shot("Keep");Drag(-122);await Shot("Delete");Drag(0);
                    await Shot("Compact",640,496);
                }
                index=48;kept=35;deleted=13;
                await ShowNext();await Shot(mode+"-Summary");
                if(mode=="Dark")await Shot("Compact-summary",640,496);
                deck.Clear();last=null;index=kept=deleted=0;
                await ShowNext();await Shot(mode+"-Empty");
                OpenFolders();while(search!=null)await Task.Delay(30);
                options=new(){"Pictures/Camera Roll","Pictures/Screenshots","Documents/Family","Pictures/Holidays","Desktop/Photos","Downloads/Camera","Documents/Travel","Pictures/Wallpapers"};
                options=options.Select(s=>Path.GetFullPath(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),s))).ToList();
                detected=new();int total=128;foreach(var path in options){detected[path]=total;total-=10;}
                draft=new(){options[0]};BuildNav();RefreshFolders();await Shot(mode+"-Folders");
                if(mode=="Dark"){await Shot("Compact-folders",640,496);SetGallery(false);await Shot("List");SetGallery(true);}
                Dismiss();
            }
        }
        Note("Complete");Application.Current.Shutdown();
    }
}
#endif






