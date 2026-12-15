using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using Forms=System.Windows.Forms;

namespace BareCapture;
public static class Native
{
    [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr context);
    [DllImport("dwmapi.dll")] public static extern int DwmFlush();
    [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr window,int attribute,ref int value,int size);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr window);
    [StructLayout(LayoutKind.Sequential)] public struct Point { public int X,Y; }
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out Point p);
    [DllImport("user32.dll",SetLastError=true)] public static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int w,int h,uint flags);
    [DllImport("user32.dll",SetLastError=true)] public static extern bool RegisterHotKey(IntPtr hwnd,int id,uint modifiers,uint key);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr hwnd,int id);
    [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr handle);
}
public sealed record ScreenSnapshot(BitmapSource Image, Int32Rect Bounds, DateTime CapturedAt);
public interface IScreenCaptureService { ScreenSnapshot Capture(); }
public sealed class GdiCaptureService : IScreenCaptureService
{
    public ScreenSnapshot Capture()
    {
        var b=Forms.SystemInformation.VirtualScreen;
        using var bitmap=new System.Drawing.Bitmap(b.Width,b.Height,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        using(var graphics=System.Drawing.Graphics.FromImage(bitmap)) graphics.CopyFromScreen(b.Left,b.Top,0,0,b.Size,System.Drawing.CopyPixelOperation.SourceCopy);
        var handle=bitmap.GetHbitmap();
        try { var image=Imaging.CreateBitmapSourceFromHBitmap(handle,IntPtr.Zero,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions()); image.Freeze(); return new(image,new(b.X,b.Y,b.Width,b.Height),DateTime.Now); }
        finally { Native.DeleteObject(handle); }
    }
}
public static class Output
{
    public static void Save(BitmapSource image,string path)
    {
        string temp=path+".writing-"+Guid.NewGuid().ToString("N");
        try
        {
            using(var file=new FileStream(temp,FileMode.CreateNew)){var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));encoder.Save(file);file.Flush(true);}
            File.Move(temp,path,false);
        }
        finally{if(File.Exists(temp))File.Delete(temp);}
    }
    public static string UniqueName(string directory)
    { Directory.CreateDirectory(directory); return Path.Combine(directory,DateTime.Now.ToString("yyyy-MM-dd_HHmmss_fff")+"_"+Guid.NewGuid().ToString("N")[..6]+".png"); }
    public static void Copy(BitmapSource image)
    {
        using var png=new MemoryStream();var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));encoder.Save(png);png.Position=0;
        var data=new DataObject();data.SetImage(image);data.SetData("PNG",png);
        for(int i=0;;i++) try { Clipboard.SetDataObject(data,true); return; } catch(COMException) { if(i==4)throw; Thread.Sleep(35); }
    }
    public static BitmapSource Load(string path,int width=0)
    { var b=new BitmapImage(); b.BeginInit(); b.CacheOption=BitmapCacheOption.OnLoad; if(width>0)b.DecodePixelWidth=width; b.UriSource=new Uri(path); b.EndInit(); b.Freeze(); return b; }
}
public sealed class AppSettings
{
    public bool CloseToTray {get;set;}=true;
    public bool Topmost {get;set;}
    public bool StartWithWindows {get;set;}
    public bool CaptureOnLaunch {get;set;}
    public bool NotifyAfterCapture {get;set;}
    public bool CopyAfterCapture {get;set;}
    public bool OpenEditor {get;set;}=true;
    public bool AutoSave {get;set;}
    public bool ClearHistoryOnExit {get;set;}=true;
    public int HistoryLimit {get;set;}=20;
    public string SavePath {get;set;}=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),"BareCapture");
    public string GuideColor {get;set;}="#FF0000";
    public string RectangleColor {get;set;}="#FF0000";
    public int StrokeWidth {get;set;}=5;
    public uint[] Keys {get;set;}={0x43,0x51,0x41};
    public uint[] Modifiers {get;set;}={6,6,6};
    public AppSettings Clone()=>JsonSerializer.Deserialize<AppSettings>(JsonSerializer.Serialize(this))!;
    public void Normalize()
    {
        HistoryLimit=new[]{10,20,50,100}.Contains(HistoryLimit)?HistoryLimit:20;StrokeWidth=Math.Clamp(StrokeWidth,1,20);
        if(Keys==null||Keys.Length!=3||Keys.Any(k=>k==0||k>254))Keys=new uint[]{0x43,0x51,0x41};
        if(Modifiers==null||Modifiers.Length!=3)Modifiers=new uint[]{6,6,6};else for(int i=0;i<3;i++)Modifiers[i]&=15;
        try{System.Windows.Media.ColorConverter.ConvertFromString(GuideColor);}catch{GuideColor="#FF0000";}
        try{System.Windows.Media.ColorConverter.ConvertFromString(RectangleColor);}catch{RectangleColor="#FF0000";}
        if(string.IsNullOrWhiteSpace(GuideColor))GuideColor="#FF0000";if(string.IsNullOrWhiteSpace(RectangleColor))RectangleColor="#FF0000";
        if(string.IsNullOrWhiteSpace(SavePath)||!Path.IsPathFullyQualified(SavePath))SavePath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),"BareCapture");
        if(!OpenEditor&&!CopyAfterCapture&&!AutoSave)OpenEditor=true;
    }
    public static string Root => Environment.GetEnvironmentVariable("BARECAPTURE_DATA_DIR") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BareCapture");
    public static AppSettings Load()
    {
        try { var s=JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(Path.Combine(Root,"settings.json"))) ?? new(); s.Normalize();return s; } catch { return new(); }
    }
    public void Save() { Normalize();Directory.CreateDirectory(Root); string p=Path.Combine(Root,"settings.json"); File.WriteAllText(p+".tmp",JsonSerializer.Serialize(this,new JsonSerializerOptions{WriteIndented=true})); File.Move(p+".tmp",p,true); }
}
public sealed record HistoryItem(string Path, BitmapSource Thumbnail)
{ public override string ToString()=>System.IO.Path.GetFileNameWithoutExtension(Path); }
public sealed class CaptureHistory
{
    readonly string directory=Path.Combine(AppSettings.Root,"history");
    public List<HistoryItem> Items {get;}=new();
    public CaptureHistory(int limit) { Directory.CreateDirectory(directory); foreach(var p in Directory.GetFiles(directory,"*.png").OrderByDescending(File.GetLastWriteTime).Take(limit)) try { Items.Add(new(p,Output.Load(p,160))); } catch {} Trim(limit); }
    public void Add(BitmapSource image,int limit) { var path=Output.UniqueName(directory); Output.Save(image,path); Items.Insert(0,new(path,Output.Load(path,160))); Trim(limit); }
    public void Trim(int limit) { var keep=Items.Take(limit).Select(i=>i.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);foreach(var p in Directory.GetFiles(directory,"*.png"))if(!keep.Contains(p))File.Delete(p);if(Items.Count>limit)Items.RemoveRange(limit,Items.Count-limit); }
    public void Clear() { foreach(var p in Directory.GetFiles(directory,"*.png"))File.Delete(p); Items.Clear(); }
}
public sealed class Hotkeys : IDisposable
{
    readonly HwndSource source; readonly Action<int> action;
    public Hotkeys(Action<int> action) { this.action=action; source=new HwndSource(new HwndSourceParameters("BareCapture.Hotkeys"){Width=0,Height=0,WindowStyle=0,ParentWindow=new IntPtr(-3)}); source.AddHook(Hook); }
    IntPtr Hook(IntPtr hwnd,int msg,IntPtr w,IntPtr l,ref bool handled) { if(msg==0x312) { handled=true; action(w.ToInt32()); } return IntPtr.Zero; }
    public List<int> Register(AppSettings settings)
    { var failed=new List<int>(); for(int i=0;i<3;i++)Native.UnregisterHotKey(source.Handle,i);for(int i=0;i<3;i++)if(!Native.RegisterHotKey(source.Handle,i,settings.Modifiers[i]|0x4000,settings.Keys[i]))failed.Add(i);return failed; }
    public void Dispose() { for(int i=0;i<3;i++)Native.UnregisterHotKey(source.Handle,i); source.Dispose(); }
}
public static class StartupRegistration
{
    const string Run=@"Software\Microsoft\Windows\CurrentVersion\Run";
    const string Approval=@"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    const string Name="BareCapture";
    static string Command=>"\""+UpdateIntegration.Host+"\" --tray";

    internal static bool Enabled(Microsoft.Win32.RegistryKey root)
    {
        using var run=root.OpenSubKey(Run);
        if(run?.GetValue(Name) is not string command || string.IsNullOrWhiteSpace(command))return false;
        using var approval=root.OpenSubKey(Approval);
        return approval?.GetValue(Name) is not byte[] state || state.Length==0 || state[0] is 0 or 2 or 6;
    }

    // Migrate older launcher paths without overriding a Windows startup preference.
    public static void RefreshPath()
    {
        using var run=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(Run,true);
        if(run?.GetValue(Name) is string old && old!=Command && File.Exists(UpdateIntegration.Host))
            run.SetValue(Name,Command);
    }

    internal static void Save(Microsoft.Win32.RegistryKey root,bool enabled,string command,Action saveSettings)
    {
        using var run=root.CreateSubKey(Run);
        using var approval=root.CreateSubKey(Approval);
        var oldCommand=run.GetValue(Name);
        var oldState=approval.GetValue(Name);
        try
        {
            if(enabled)
            {
                run.SetValue(Name,command);
                approval.SetValue(Name,new byte[12]{2,0,0,0,0,0,0,0,0,0,0,0});
            }
            else run.DeleteValue(Name,false);
            if(Enabled(root)!=enabled)throw new IOException("Windows 시작프로그램 설정을 확인할 수 없습니다.");
            saveSettings();
        }
        catch
        {
            if(oldCommand==null)run.DeleteValue(Name,false);else run.SetValue(Name,oldCommand);
            if(oldState==null)approval.DeleteValue(Name,false);else approval.SetValue(Name,oldState);
            throw;
        }
    }

    public static void Apply(bool enabled,Action saveSettings)
    {
        if(enabled && !File.Exists(UpdateIntegration.Host))throw new FileNotFoundException("배포용 실행 런처가 없습니다.");
        Save(Microsoft.Win32.Registry.CurrentUser,enabled,Command,saveSettings);
    }
}
