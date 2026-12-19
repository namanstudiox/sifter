using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using static System.Windows.Visibility;

public partial class Deck {
    List<string> draft=new();
    bool editing=>Picker.Visibility==Visible;
    void OpenFolders(){
        draft=new(library.Folders);
        options=new(draft);
        detected.Clear();
        section="All folders";Filter.Clear();BuildNav();
        PickerError.Text="";
        Picker.Visibility=Visible;Appear(Picker);
        Viewer.Visibility=Progress.Visibility=Dock.Visibility=EndUndo.Visibility=Folders.Visibility=Notice.Visibility=Collapsed;
        Ambient.Source=null;
        RefreshFolders();
        FindFolders();
    }
    CancellationTokenSource? search;
    Dictionary<string,int> detected=new(StringComparer.OrdinalIgnoreCase);
    List<string> options=new();
    async void FindFolders(){
        search?.Cancel();
        var job=search=new CancellationTokenSource();
        FolderStatus.Text="Finding photo folders…";
        try{
            var result=await Task.Run(()=>library.Discover(job.Token));
            if(job.IsCancellationRequested)return;
            detected=result;
            options=options.Concat(result.OrderByDescending(k=>k.Value).Select(k=>k.Key)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            BuildNav();RefreshFolders();Appear(FolderList);
        }catch(OperationCanceledException){}
        catch(Exception){if(!job.IsCancellationRequested)FolderStatus.Text="Couldn’t finish searching. Add a folder manually.";}
        finally{if(search==job){search=null;UpdateSelection();}}
    }
    string section="All folders";
    string Place(string path){
        string home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string relative=Path.GetRelativePath(home,path);
        var first=relative.Split(Path.DirectorySeparatorChar)[0];
        if(first.StartsWith("OneDrive",StringComparison.OrdinalIgnoreCase))return "OneDrive";
        return first is "Pictures" or "Documents" or "Downloads" or "Desktop" ? first:"Other";
    }
    void BuildNav(){
        LibraryNav.Children.Clear(); Places.Children.Clear();
        var groups=options.GroupBy(Place).OrderByDescending(g=>g.Count()).Select(g=>g.Key).ToList();
        if(section!="Selected" && !groups.Contains(section))section="All folders";
        foreach(var name in new[]{"All folders","Selected"}.Concat(groups)){
            string glyph=name switch{
                "All folders"=>"\uE80A","Selected"=>"\uE930","Pictures"=>"\uEB9F","Documents"=>"\uE8A5",
                "Desktop"=>"\uE7F4","Downloads"=>"\uE896","OneDrive"=>"\uE753",_=>"\uE8B7"
            };
            var line=new DockPanel();
            line.Children.Add(new TextBlock{Text=glyph,Style=(Style)FindResource("glyph")});
            line.Children.Add(new TextBlock{Text=name,FontSize=14,TextTrimming=TextTrimming.CharacterEllipsis});
            var entry=new RadioButton{GroupName="locations",Style=(Style)FindResource("Nav"),Content=line,IsChecked=section==name};
            System.Windows.Automation.AutomationProperties.SetName(entry,name);
            entry.Checked+=(_,_)=>{section=name; Filter.Clear();RefreshFolders();FolderScroll.ScrollToTop();Appear(FolderList);};
            (name is "All folders" or "Selected"?LibraryNav:Places).Children.Add(entry);
        }
    }
    void UpdateSelection(){
        bool initial=library.Folders.Count==0;
        CancelFolders.Visibility=initial?Collapsed:Visible;
        ApplyFolders.IsEnabled=!initial||draft.Count>0;
        ApplyFolders.Content=draft.Count==0&&!initial?"Clear selection":"Start sorting";
        Summary.Text=draft.Count==0?"No folders selected":$"{draft.Count} folder{(draft.Count==1?"":"s")} selected";
        int sum=draft.Sum(p=>detected.GetValueOrDefault(p));
        Totals.Text=draft.Count==0?"Choose a folder to begin":draft.All(detected.ContainsKey)?$"{sum:N0} photo{(sum==1?"":"s")}":"Selection saved on scan";
        int n=FolderList.Children.Count;
        if(search==null && !FolderStatus.Text.StartsWith("Couldn’t"))
            FolderStatus.Text=$"{n} folder{(n==1?"":"s")}   ·   Subfolders are separate";
        Empty.Text=n>0?"":search!=null?"Finding photo folders…":Filter.Text.Length>0?"No matching folders":section=="Selected"?"Choose folders from All folders to see them here.":"No folders found. Use Add folders to browse.";
    }
    void FitRows(){
        double w=FolderScroll.ViewportWidth;
        if(w<=0)w=Math.Max(300,FolderScroll.ActualWidth-16);
        int columns=gallery?Math.Max(2,(int)(w/196)):1;
        double width=Math.Floor((w-2)/columns);
        FolderList.ItemWidth=width;
        FolderList.ItemHeight=gallery?Math.Clamp(Math.Round(width*.61)+72,160,224):64;
        foreach(CheckBox box in FolderList.Children)box.Height=FolderList.ItemHeight;
    }
    void RefreshFolders(){
        PickerTitle.Text=section=="All folders"?"Photo library":section;
        Placeholder.Visibility=Filter.Text.Length==0?Visible:Collapsed;
        FolderList.Children.Clear();
        foreach(string path in options){
            if(section=="Selected"?!draft.Contains(path,StringComparer.OrdinalIgnoreCase):section!="All folders"&&Place(path)!=section)continue;
            if(!path.Contains(Filter.Text.Trim(),StringComparison.OrdinalIgnoreCase))continue;
            var dir=new DirectoryInfo(path);
            var row=new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.ColumnDefinitions.Add(new ColumnDefinition{Width=GridLength.Auto});
            var label=new StackPanel();
            label.Children.Add(new TextBlock{Text=dir.Name,FontWeight=FontWeights.SemiBold,TextTrimming=TextTrimming.CharacterEllipsis});
            label.Children.Add(new TextBlock{Text=dir.Parent?.FullName.Replace(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Home").Replace("\\","  ›  "),Opacity=.65,FontSize=13,Margin=new Thickness(0,2,0,0),TextTrimming=TextTrimming.CharacterEllipsis});
            row.Children.Add(label);
            var count=new TextBlock{Text=detected.TryGetValue(path,out int n)?$"{n:N0}":"—",VerticalAlignment=VerticalAlignment.Center,Opacity=.87,FontSize=14,FontFamily=(FontFamily)FindResource("Mono"),Margin=new Thickness(12,0,0,0)};
            Grid.SetColumn(count,1);
            row.Children.Add(count);
            var box=new CheckBox{Style=(Style)FindResource(gallery?"Album":"FolderCheck"),Content=gallery?Album(dir,path):row,ToolTip=path,IsChecked=draft.Contains(path,StringComparer.OrdinalIgnoreCase)};
            System.Windows.Automation.AutomationProperties.SetName(box,path);
            box.Click+=(_,_)=>{
                draft.RemoveAll(p=>StringComparer.OrdinalIgnoreCase.Equals(p,path));
                if(box.IsChecked==true)draft.Add(path);
                if(section=="Selected")RefreshFolders();else UpdateSelection();
            };
            Lift(box);FolderList.Children.Add(box);
        }
        FitRows();
        UpdateSelection();
    }
    void Dismiss(){
        search?.Cancel();
        Picker.Visibility=Collapsed;
        Viewer.Visibility=Progress.Visibility=Dock.Visibility=EndUndo.Visibility=Folders.Visibility=Notice.Visibility=Visible;
        Dock.Visibility=Progress.Visibility=active?Visible:Collapsed;
        EndUndo.Visibility=!active&&last!=null?Visible:Collapsed;
        Appear(Viewer);
        Backdrop();
    }
    void SetupFolders(){
        GridMode.Click+=(_,_)=>SetGallery(true);
        ListMode.Click+=(_,_)=>SetGallery(false);
        SetGallery(true);
        Closed+=(_,_)=>search?.Cancel();
        FolderScroll.SizeChanged+=(_,_)=>FitRows();
        FolderScroll.ScrollChanged+=(_,e)=>{if(e.ViewportWidthChange!=0)FitRows();};
        Filter.TextChanged+=(_,_)=>{RefreshFolders();FolderScroll.ScrollToTop();};
        Folders.Click+=(_,_)=>{if(!busy&&origin==null)OpenFolders();};
        CancelFolders.Click+=(_,_)=>Dismiss();
        AddFolder.Click+=(_,_)=>{
            var dialog=new OpenFolderDialog{Title="Select photo folders • subfolders are separate",Multiselect=true};
            if(dialog.ShowDialog(this)!=true)return;
            options=options.Concat(dialog.FolderNames).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            draft=draft.Concat(dialog.FolderNames).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            section="All folders";Filter.Clear();BuildNav();RefreshFolders();
            FolderScroll.ScrollToEnd();
        };
        ApplyFolders.Click+=async (_,_)=>{
            Picker.IsEnabled=false;
            if(preload!=null)await preload;
            Picker.IsEnabled=true;
            queued=null;preload=null;
            try{library.SaveFolders(draft);}
            catch(Exception ex){PickerError.Text=ex.Message;return;}
            deck.Clear();index=kept=deleted=0;last=null;
            Picture.ImageSource=null;
            if(draft.Count==0){OpenFolders();return;}
            Dismiss();
            await Rescan();
        };
    }
    async Task Rescan(){
        Lock(true);
        LoadingState(true);
        Notice.Text="";
        deck=await Task.Run(library.Scan);
        await ShowNext();
    }
}




