using System.IO;
using System.Text.Json;
using System.Windows.Media.Imaging;
using static System.Environment;

record Photo(string Path,long Length,long Modified) {
    public static Photo Read(string path){
        var f=new FileInfo(path);
        return new(path,f.Length,f.LastWriteTimeUtc.Ticks);
    }
}
class Library(string storage,bool isolated=false) {
    readonly string file=Path.Combine(storage,"kept.json");
    HashSet<Photo> saved=new();
    public void Load(){
        if(File.Exists(file)) saved=JsonSerializer.Deserialize<HashSet<Photo>>(File.ReadAllText(file)) ?? new();
    }
    public bool Saved(Photo p)=>saved.Contains(p);
    public void Save(Photo p,bool keep){
        if(keep==Saved(p)) return;
        Directory.CreateDirectory(storage);
        if(keep) saved.Add(p); else saved.Remove(p);
        try{
            File.WriteAllText(file+".tmp",JsonSerializer.Serialize(saved));
            File.Move(file+".tmp",file,true);
        }catch{
            if(keep) saved.Remove(p); else saved.Add(p);
            throw;
        }
    }
    static readonly HashSet<string> excluded=new(StringComparer.OrdinalIgnoreCase){"AppData","Windows","Program Files","Program Files (x86)","ProgramData","$Recycle.Bin","System Volume Information"};
    static readonly HashSet<string> types=new(StringComparer.OrdinalIgnoreCase){".jpg",".jpeg",".png",".webp",".gif",".bmp",".heic"};
    static readonly System.Text.RegularExpressions.Regex assetFolder=new(
        @"(^\.|_files$|\.files$|\.photoslibrary$|(?:^|[\W_])(?:codex|outputs?|test-results|storybook|playwright|artifacts?|assets?|resources?|thumbs?|thumbnails?|cache|icons?|sprites?|textures?|library|libraries|plugins?|packages?|vendor|node_modules|site-packages|venv|src|build|dist|bin|obj|static|public|projects?|templates?|exports?|previews?|backups?|dependencies|wwwroot|htmlfiles|media|logos?|graphics|artwork|game|games|unity)(?:[\W_]|$))",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase|System.Text.RegularExpressions.RegexOptions.CultureInvariant);
    static readonly string[] markers={".git",".svn",".idea",".vscode","node_modules",".venv","package.json","pyproject.toml","requirements.txt","Cargo.toml","go.mod","project.godot","CMakeLists.txt","index.html","Assets","*.sln","*.csproj","*.exe","*.dll","*.py","*.js","*.html","*.uproject"};
    static bool SafeFolder(DirectoryInfo d,bool root){
        if(!d.Exists || excluded.Contains(d.Name) || assetFolder.IsMatch(d.Name) || d.LinkTarget!=null ||
           (d.Attributes&(FileAttributes.Hidden|FileAttributes.System|FileAttributes.Offline))!=0)return false;
        return !d.EnumerateFileSystemInfos().Any(f=>markers.Any(m=>(!root || (m!="*.exe" && m!="*.html" && m!="Assets")) && System.IO.Enumeration.FileSystemName.MatchesSimpleExpression(m,f.Name,true)));
    }
    static bool Candidate(FileInfo f){
        if(!types.Contains(f.Extension)||!f.Exists||f.LinkTarget!=null||
           (f.Attributes&(FileAttributes.Hidden|FileAttributes.System|FileAttributes.Offline|(FileAttributes)0x400000))!=0)return false;
        return !System.Text.RegularExpressions.Regex.IsMatch(f.Name,@"(^|[\W_])(favicon|icon|logo|sprite|texture|thumb|thumbnail|banner|button|avatar|placeholder|watermark|badge|splash)([\W_]|$)",System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    }
    readonly string selectionFile=Path.Combine(storage,"folders.json");
    public List<string> Folders {get;private set;}=new();
    public void ReadFolders(){
        Folders=File.Exists(selectionFile)?JsonSerializer.Deserialize<List<string>>(File.ReadAllText(selectionFile))??new():new();
    }
    public void SaveFolders(IEnumerable<string> paths){
        var next=paths.Select(p=>Path.TrimEndingDirectorySeparator(Path.GetFullPath(p))).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        Directory.CreateDirectory(storage);
        File.WriteAllText(selectionFile+".tmp",JsonSerializer.Serialize(next));
        File.Move(selectionFile+".tmp",selectionFile,true);
        Folders=next;
        approved.Clear();
    }
    readonly HashSet<string> approved=new(StringComparer.OrdinalIgnoreCase);
    public List<string> Skipped {get;}=new();
    bool Allowed(DirectoryInfo dir){
        if(!Folders.Contains(dir.FullName,StringComparer.OrdinalIgnoreCase)||dir.Parent==null)return false;
        for(var d=dir;d!=null;d=d.Parent){
            if(d.LinkTarget!=null || (d.Attributes&FileAttributes.ReparsePoint)!=0)return false;
            if(!isolated && (excluded.Contains(d.Name)||assetFolder.IsMatch(d.Name)))return false;
        }
        return SafeFolder(dir,true);
    }
    public bool InScope(Photo p){
        var f=new FileInfo(p.Path);
        if(f.Directory is not {} dir || !approved.Contains(dir.FullName))return false;
        for(var d=dir;d!=null;d=d.Parent)
            if((d.Attributes&FileAttributes.ReparsePoint)!=0)return false;
        return Candidate(f) && (f.Attributes&FileAttributes.ReparsePoint)==0 && Photo.Read(p.Path)==p;
    }
    public bool CanRecycle(Photo p)=>InScope(p)&&Allowed(new FileInfo(p.Path).Directory!);
    IEnumerable<string> PersonalRoots(){
        if(isolated){yield return storage;yield break;}
        string home=GetFolderPath(SpecialFolder.UserProfile);
        foreach(var key in new[]{SpecialFolder.MyPictures,SpecialFolder.DesktopDirectory,SpecialFolder.MyDocuments})
            yield return GetFolderPath(key);
        foreach(var name in new[]{"Pictures","Desktop","Downloads","Documents","OneDrive","DCIM","Photos"})
            yield return Path.Combine(home,name);
        foreach(var name in new[]{"OneDrive","OneDriveConsumer","OneDriveCommercial"})
            yield return GetEnvironmentVariable(name)??"";
        foreach(var path in Directory.GetDirectories(home,"OneDrive - *"))yield return path;
        if(Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders","{374DE290-123F-4565-9164-39C4925E467B}",null) is string downloads)yield return downloads;
    }
    public Dictionary<string,int> Discover(CancellationToken token){
        var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var found=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
        void Visit(DirectoryInfo dir,bool root){
            token.ThrowIfCancellationRequested();
            try{
                if(dir.Parent==null||!dir.Exists||!seen.Add(dir.FullName))return;
                if(root){
                    for(var d=dir;d!=null;d=d.Parent)
                        if((d.Attributes&FileAttributes.ReparsePoint)!=0||(!isolated&&(excluded.Contains(d.Name)||assetFolder.IsMatch(d.Name))))return;
                }
                if((dir.Attributes&FileAttributes.ReparsePoint)!=0||!SafeFolder(dir,root))return;
                int count=0;
                foreach(var item in dir.EnumerateFileSystemInfos()){
                    token.ThrowIfCancellationRequested();
                    if(item is DirectoryInfo sub)Visit(sub,false);
                    else if(item is FileInfo f && (f.Attributes&FileAttributes.ReparsePoint)==0 && Candidate(f))count++;
                }
                if(count>0)found.Add(dir.FullName,count);
            }catch(Exception e)when(e is IOException or UnauthorizedAccessException){}
        }
        foreach(var path in PersonalRoots())if(!string.IsNullOrWhiteSpace(path))Visit(new DirectoryInfo(path),true);
        return found;
    }
    public List<Photo> Scan(){
        approved.Clear();Skipped.Clear();
        List<Photo> photos=new();
        foreach(string path in Folders){
            try{
                var dir=new DirectoryInfo(path);
                if(!Allowed(dir)){Skipped.Add(path);continue;}
                if(!approved.Add(dir.FullName))continue;
                foreach(var f in dir.EnumerateFiles("*",SearchOption.TopDirectoryOnly)){
                    try{
                        if((f.Attributes&FileAttributes.ReparsePoint)!=0||!Candidate(f))continue;
                        var p=Photo.Read(f.FullName);
                        if(!Saved(p))photos.Add(p);
                    }catch(Exception e) when(e is IOException or UnauthorizedAccessException){}
                }
            }catch(Exception e) when(e is IOException or UnauthorizedAccessException or ArgumentException){Skipped.Add(path);}
        }
        return photos.OrderByDescending(p=>p.Modified).ToList();
    }
    public static BitmapSource Preview(Photo p){
        using var stream=File.OpenRead(p.Path);
        var frame=BitmapFrame.Create(stream,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None);
        int orientation=1;
        try{if(frame.Metadata is BitmapMetadata meta && meta.GetQuery("/app1/ifd/{ushort=274}") is ushort o) orientation=o;}catch{}
        var image=new BitmapImage();
        stream.Position=0;
        image.BeginInit();
        image.CacheOption=BitmapCacheOption.OnLoad;
        image.StreamSource=stream;
        image.DecodePixelWidth=Math.Min(frame.PixelWidth,2200);
        image.Rotation=orientation switch {3=>Rotation.Rotate180,6=>Rotation.Rotate90,8=>Rotation.Rotate270,_=>Rotation.Rotate0};
        image.EndInit();
        image.Freeze();
        return image;
    }
}






