#if REVIEW
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
public partial class Deck{
    async Task Shoot(string root){
        var source=Path.GetFullPath(@"Launch\Source");
        var album=Directory.CreateDirectory(Path.Combine(root,"Weekender"));
        var files=new List<Photo>();
        for(int n=0;n<4;n++){
            var file=Path.Combine(album.FullName,$"IMG_{3142+n}.png");
            File.Copy(Path.Combine(source,$"photo{n}.png"),file);
            File.SetLastWriteTime(file,new DateTime(2026,6,14,18,n,0));
            files.Add(Photo.Read(file));
        }
        Width=1200;Height=760;
        void Save(string name){
            Shell.UpdateLayout();
            var bitmap=new RenderTargetBitmap(1800,1140,144,144,PixelFormats.Pbgra32);
            bitmap.Render(Shell);
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var stream=File.Create(Path.Combine(source,name+".png"));encoder.Save(stream);
        }
        OpenFolders();while(search!=null)await Task.Delay(30);
        options=new[]{"Pictures/Weekender","Pictures/Camera Roll","Pictures/Screenshots","Documents/Family","Pictures/Summer","Desktop/Photos","Downloads/Camera","Documents/Favorites"}.Select(s=>Path.GetFullPath(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),s))).ToList();
        detected=new();int[] counts={400,231,86,79,58,47,22,15};int j=0;foreach(string p in options)detected[p]=counts[j++];
        draft=new();BuildNav();RefreshFolders();await Task.Delay(550);Save("choose");
        ((CheckBox)FolderList.Children[0]).IsChecked=true;
        draft.Add(options[0]);UpdateSelection();await Task.Delay(320);Save("chosen");
        library.SaveFolders(new[]{album.FullName});library.Scan();Dismiss();
        deck=Enumerable.Repeat(files[0],400).ToList();
        async Task Frame(int i,int n,int k,bool day,string key){
            Palette(day);index=i;kept=k;deleted=i-k;deck[i]=files[n];
            last=i==0?null:new Choice(files[n],null,false,index-1);
            queued=null;preload=null;
            await ShowNext();await Task.Delay(500);Drag(0);Save(key);
            if(key is "car" or "rain" or "coast"){
                var sign=key=="rain"?-1:1;
                Drag(120*sign);Save(key+"-feedback");
                Drag(0);
                Card.Visibility=Visibility.Hidden;Save(key+"-plate");Card.Visibility=Visibility.Visible;
                for(int a=1;a<=22;a++){
                    double t=a/22.0;
                    Drag(sign*(t<.55?120*Math.Sin(t/.55*Math.PI/2):120+1140*Math.Pow((t-.55)/.45,2.2)));
                    Save(key+a);
                }
            }
        }
        await Frame(0,0,0,false,"car");
        await Frame(1,1,1,false,"rain");
        await Frame(2,2,1,false,"sun");
        await Frame(164,3,104,true,"surf");
        await Frame(399,2,283,true,"coast");
        index=400;kept=284;deleted=116;await ShowNext();await Task.Delay(520);Save("finish");
        Palette(false);await Task.Delay(350);Save("finishdark");
        Application.Current.Shutdown();
    }
}
#endif
