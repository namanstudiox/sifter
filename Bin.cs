using System.IO;
using System.Runtime.InteropServices;

static class Bin {
    [DllImport("shell32.dll", CharSet=CharSet.Unicode, PreserveSig=false)]
    static extern void SHCreateItemFromParsingName(string path, IntPtr ctx, ref Guid iid, out IShellItem item);

    public static string Send(string path) {
        if(new DriveInfo(Path.GetPathRoot(path)!).DriveType!=DriveType.Fixed)
            throw new IOException("Recycling requires a local fixed drive.");
        var id=typeof(IShellItem).GUID;
        SHCreateItemFromParsingName(path,0,ref id,out var item);
        var op=(IOperation)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("3AD05575-8857-4850-9277-11B85BDB8E09"))!)!;
        var guard=new Guard();
        try {
            op.SetOperationFlags(0x80000 | 0x400 | 0x4 | 0x100000);
            op.DeleteItem(item,guard);
            op.PerformOperations();
            return guard.Result ?? throw new IOException("Recycle Bin move unconfirmed. Check the original folder and Recycle Bin.");
        } finally { Marshal.ReleaseComObject(op); Marshal.ReleaseComObject(item); }
    }
    public static async Task Restore(string binPath,string path) {
        if(File.Exists(path)||Directory.Exists(path)) throw new IOException("The original name is in use. Undo paused.");
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")!)!;
        foreach(dynamic entry in shell.NameSpace(10).Items()) {
            if(!string.Equals((string)entry.Path,binPath,StringComparison.OrdinalIgnoreCase)) continue;
            entry.InvokeVerb("undelete");
            for(int i=0;i<100;i++) {
                if(File.Exists(path)&&!File.Exists(binPath)) return;
                await Task.Delay(60);
            }
            break;
        }
        throw new IOException("Restore could not be confirmed. Check the Recycle Bin.");
    }
}
[ComImport,Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IShellItem {
    void Bind(); void Parent();
    void GetDisplayName(uint format,[MarshalAs(UnmanagedType.LPWStr)] out string name);
}
[ComImport,Guid("947AAB5F-0A5C-4C13-B4D6-4BF7836FC9F8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IOperation {
    void Advise(); void Unadvise(); void SetOperationFlags(uint flags);
    void Message(); void Dialog(); void Properties(); void Owner(); void Apply(); void ApplyMany();
    void Rename(); void RenameMany(); void Move(); void MoveMany(); void Copy(); void CopyMany();
    void DeleteItem(IShellItem item,ISink sink); void DeleteMany(); void NewItem(); void PerformOperations();
}
[ComVisible(true),Guid("04b0f1a7-9490-44bc-96e1-4296a31252e2"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface ISink {
    void Start(); void Finish(int hr);
    void PreRename(uint f,nint a,nint b); void PostRename(uint f,nint a,nint b,int hr,nint c);
    void PreMove(uint f,nint a,nint b,nint c); void PostMove(uint f,nint a,nint b,nint c,int hr,nint d);
    void PreCopy(uint f,nint a,nint b,nint c); void PostCopy(uint f,nint a,nint b,nint c,int hr,nint d);
    [PreserveSig] int PreDelete(uint flags,nint item);
    void PostDelete(uint flags,nint item,int hr,IShellItem? result);
    void PreNew(uint f,nint a,nint b); void PostNew(uint f,nint a,nint b,nint c,uint attrs,int hr,nint d);
    void Update(uint total,uint done); void Reset(); void Pause(); void Resume();
}
[ComVisible(true),ClassInterface(ClassInterfaceType.None)]
public class Guard:ISink {
    public string? Result;
    public int PreDelete(uint flags,nint item) => (flags & 0x80)!=0 ? 0 : unchecked((int)0x80004004);
    public void PostDelete(uint flags,nint item,int hr,IShellItem? result){
        if(hr>=0 && result!=null){ result.GetDisplayName(0x80058000,out var name); Result=name; }
    }
    public void Start(){} public void Finish(int hr){}
    public void PreRename(uint f,nint a,nint b){} public void PostRename(uint f,nint a,nint b,int hr,nint c){}
    public void PreMove(uint f,nint a,nint b,nint c){} public void PostMove(uint f,nint a,nint b,nint c,int hr,nint d){}
    public void PreCopy(uint f,nint a,nint b,nint c){} public void PostCopy(uint f,nint a,nint b,nint c,int hr,nint d){}
    public void PreNew(uint f,nint a,nint b){} public void PostNew(uint f,nint a,nint b,nint c,uint attrs,int hr,nint d){}
    public void Update(uint total,uint done){} public void Reset(){} public void Pause(){} public void Resume(){}
}
