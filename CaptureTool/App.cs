using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using System.Windows.Threading;
using Forms=System.Windows.Forms;

namespace BareCapture;
public static class Program
{
    [STAThread] public static void Main(string[] args)
    {
        Native.SetProcessDpiAwarenessContext(new IntPtr(-4));
        if(args.Contains("--self-test")) { Environment.Exit(SelfTests.Run()); return; }
        if(args.Contains("--preview")){var previewApp=new Application();Ui.Install(previewApp);UiPreview.Run();return;}
        if(!UpdateIntegration.Enter(args))return;
        if(args.Contains("--integration-probe"))
        {
            // Isolated test mode: no screen, tray, hotkeys, clipboard or real settings access.
            File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"probe.ready"),Ui.Version);
            if(args.Contains("--probe-check"))
            {
                try
                {
                    var latest=UpdateIntegration.CheckAsync().GetAwaiter().GetResult();
                    File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"check.ready"),latest);
                }
                catch(Exception ex){File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"check.ready"),ex.Message);}
            }
            int seconds=int.TryParse(Environment.GetEnvironmentVariable("BARECAPTURE_PROBE_SECONDS"),out var duration)?Math.Clamp(duration,1,90):6;
            Thread.Sleep(seconds*1000);return;
        }
        using var mutex=new Mutex(true,"Local\\BareCapture.SingleInstance",out bool first);
        if(!first){MessageBox.Show("담백캡처가 이미 실행 중입니다. 트레이 아이콘을 확인해 주세요.");return;}
        var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
        Ui.Install(app);
        app.DispatcherUnhandledException+=(_,e)=>{Log(e.Exception);MessageBox.Show("작업을 완료하지 못했습니다. 다시 시도해 주세요.","담백캡처");e.Handled=true;};
        AppDomain.CurrentDomain.UnhandledException+=(_,e)=>{if(e.ExceptionObject is Exception ex)Log(ex);};
        try { var controller=new AppController(args.Contains("--tray")||Environment.GetEnvironmentVariable("BARECAPTURE_START_TRAY")=="1"); app.Exit+=(_,_)=>controller.Dispose();app.Run(); }
        catch(Exception ex){Log(ex);MessageBox.Show("프로그램을 시작하지 못했습니다. 로컬 저장 폴더의 접근 권한을 확인해 주세요.","담백캡처");}
    }
    public static void Log(Exception exception)
    {try{var dir=Path.Combine(AppSettings.Root,"logs");Directory.CreateDirectory(dir);File.AppendAllText(Path.Combine(dir,DateTime.Today.ToString("yyyyMMdd")+".log"),$"{DateTime.Now:O} {exception.GetType().Name} {exception.HResult:X8}\n");foreach(var p in Directory.GetFiles(dir,"*.log").OrderByDescending(File.GetLastWriteTime).Skip(7))File.Delete(p);}catch{}}
}
public sealed class AppController : IDisposable
{
    public AppSettings Settings {get;private set;}=AppSettings.Load();
    public CaptureHistory History {get;}
    public List<EditorWindow> Editors {get;}=new();
    readonly Window launcher; readonly Forms.NotifyIcon tray=null!; readonly Hotkeys hotkeys=null!;
    internal Window LauncherWindow=>launcher;
    bool capturing,exiting; CaptureSession? session; SettingsWindow? settingsWindow;
    public bool Exiting=>exiting;
    public AppController(bool trayOnly=false,bool preview=false)
    {
        History=new(Settings.HistoryLimit);
        launcher=new Window{Title=Ui.Title,Icon=AppIcon.Source(),SizeToContent=SizeToContent.WidthAndHeight,ResizeMode=ResizeMode.CanMinimize,Topmost=Settings.Topmost};
        launcher.Content=Ui.Launcher(()=>Capture(0),()=>Capture(1),()=>Capture(2),OpenRecent,ShowSettings,Exit,RequestUpdate);
        launcher.Closing+=(_,e)=>{if(!exiting&&Settings.CloseToTray){e.Cancel=true;launcher.Hide();}else if(!exiting){e.Cancel=true;Exit();}};
        if(preview)return;
        tray=new Forms.NotifyIcon{Text=Ui.Title,Icon=AppIcon.Create(),Visible=true,ContextMenuStrip=new Forms.ContextMenuStrip()};
        void Menu(string title,Action action)=>tray.ContextMenuStrip.Items.Add(title,null,(_,_)=>Application.Current.Dispatcher.Invoke(()=>Safe(action)));
        Menu("직접지정 캡처",()=>Capture(0));Menu("1:1 캡처",()=>Capture(1));Menu("전체화면",()=>Capture(2));Menu("결과창 열기",OpenRecent);Menu("실행창 열기",ShowLauncher);Menu("환경설정",ShowSettings);Menu("종료",Exit);
        Menu("업데이트 확인",RequestUpdate);
        tray.DoubleClick+=(_,_)=>ShowLauncher();
        hotkeys=new(Capture);RegisterHotkeys();if(!trayOnly)launcher.Show();
        if(Settings.StartWithWindows)Safe(StartupRegistration.RefreshPath);
        if(Settings.CaptureOnLaunch&&!trayOnly)Application.Current.Dispatcher.BeginInvoke(()=>Capture(0));
    }
    public void Safe(Action action){try{action();}catch(Exception ex){Program.Log(ex);MessageBox.Show("작업에 실패했습니다. 저장 위치, 파일 접근 권한 또는 클립보드를 확인해 주세요.","담백캡처",MessageBoxButton.OK,MessageBoxImage.Warning);}}
    public void RegisterHotkeys(){var failures=hotkeys.Register(Settings);if(failures.Count>0)MessageBox.Show("이 단축키는 다른 프로그램에서 사용 중입니다: "+string.Join(", ",failures.Select(i=>new[]{"직접지정","1:1","전체화면"}[i]))+"\n환경설정에서 변경해 주세요.","단축키 등록 실패");}
    public bool ApplySettings(AppSettings next,bool startupChanged)
    {
        next.Normalize();
        if(Enumerable.Range(0,3).Select(i=>(next.Keys[i],next.Modifiers[i])).Distinct().Count()!=3){MessageBox.Show("각 캡처 기능에 서로 다른 단축키를 지정해 주세요.");return false;}
        var failed=hotkeys.Register(next);
        if(failed.Count>0){hotkeys.Register(Settings);MessageBox.Show("이 단축키는 다른 프로그램에서 사용 중입니다. 기존 설정을 유지합니다.");return false;}
        try
        {
            if(startupChanged)StartupRegistration.Apply(next.StartWithWindows,next.Save);
            else next.Save();
            Settings=next;Safe(()=>History.Trim(next.HistoryLimit));launcher.Topmost=next.Topmost;foreach(var editor in Editors)editor.RefreshHistory();return true;
        }
        catch { hotkeys.Register(Settings);throw; }
    }
    public async void Capture(int mode)
    {
        if(capturing||exiting||settingsWindow!=null||mode<0||mode>2)return;capturing=true;
        var visible=Application.Current.Windows.Cast<Window>().Where(w=>w.IsVisible).ToArray();
        bool fromLauncher=launcher.IsVisible;
        void RestorePrevious()
        {
            if(exiting)return;
            if(fromLauncher)ShowLauncher();
            else if(visible.OfType<EditorWindow>().FirstOrDefault() is EditorWindow previous){launcher.Hide();previous.Show();previous.Activate();}
        }
        try
        {
            var handles=new List<IntPtr>();
            foreach(var w in Application.Current.Windows.Cast<Window>().ToArray())
            {
                var handle=new WindowInteropHelper(w).Handle;
                if(handle!=IntPtr.Zero){int disabled=1;Native.DwmSetWindowAttribute(handle,3,ref disabled,sizeof(int));handles.Add(handle);}
                w.Hide();
            }
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Native.DwmFlush();
            await Task.Delay(350); // Also let the underlying application's exposed region repaint.
            Native.DwmFlush();
            if(exiting)return;
            if(handles.Any(Native.IsWindowVisible))throw new InvalidOperationException("캡처 창 숨기기가 완료되지 않았습니다.");
            var snapshot=new GdiCaptureService().Capture();
            void Complete(BitmapSource? image)
            {
                session=null;capturing=false;if(exiting)return;
                if(image!=null)Safe(()=>Accept(image,fromLauncher));else RestorePrevious();
            }
            if(mode==2)Complete(snapshot.Image);
            else {session=new(snapshot,mode==1,(Color)ColorConverter.ConvertFromString(Settings.GuideColor),Complete);session.Show();}
        }
        catch(Exception ex){session?.Finish(true);capturing=false;session=null;if(exiting)return;RestorePrevious();Program.Log(ex);MessageBox.Show("화면을 캡처하지 못했습니다.","담백캡처");}
    }
    void Accept(BitmapSource image,bool fromLauncher)
    {
        Safe(()=>History.Add(image,Settings.HistoryLimit));foreach(var editor in Editors)editor.RefreshHistory();
        if(Settings.CopyAfterCapture)Copy(image);
        if(Settings.AutoSave)try{Output.Save(image,Output.UniqueName(Settings.SavePath));}catch(Exception ex){Program.Log(ex);MessageBox.Show("파일을 저장하지 못했습니다. 저장 위치와 남은 공간을 확인해 주세요.");}
        if(fromLauncher||Settings.OpenEditor)OpenImage(image);
        if(Settings.NotifyAfterCapture)tray.ShowBalloonTip(1500,"담백캡처",$"{image.PixelWidth} × {image.PixelHeight} 캡처 완료",Forms.ToolTipIcon.Info);
    }
    public void Copy(BitmapSource image){try{Output.Copy(image);}catch(Exception ex){Program.Log(ex);MessageBox.Show("클립보드 복사에 실패했습니다. 잠시 후 다시 시도해 주세요.");}}
    void OpenImage(BitmapSource image)
    {
        launcher.Hide();
        if(Editors.Count>0){var editor=Editors[0];editor.WindowState=WindowState.Normal;editor.Show();editor.Activate();editor.ReplaceImage(image);return;}
        var created=new EditorWindow(this,image);Editors.Add(created);created.Show();created.Activate();
    }
    public void ShowLauncher()
    {
        if(capturing||exiting)return;
        foreach(var editor in Editors)editor.Hide();
        launcher.WindowState=WindowState.Normal;launcher.Show();launcher.Activate();
    }
    void OpenRecent(){if(capturing||exiting)return;if(History.Items.Count==0){MessageBox.Show("아직 캡처한 이미지가 없습니다.");return;}Safe(()=>OpenImage(Output.Load(History.Items[0].Path)));}
    public void ShowSettings()=>Safe(()=>{if(capturing||exiting)return;if(settingsWindow!=null){settingsWindow.Activate();return;}settingsWindow=new SettingsWindow(this);var owner=Editors.FirstOrDefault(e=>e.IsVisible) as Window ?? (launcher.IsVisible?launcher:null);if(owner!=null){settingsWindow.Owner=owner;settingsWindow.WindowStartupLocation=WindowStartupLocation.CenterOwner;}try{settingsWindow.ShowDialog();}finally{settingsWindow=null;}});
    void Exit(){foreach(var editor in Editors)if(!editor.ConfirmDiscard())return;exiting=true;session?.Finish(true);Application.Current.Shutdown();}
    bool checkingUpdate;
    public async void RequestUpdate()
    {
        if(checkingUpdate||capturing||exiting||settingsWindow!=null)return;
        checkingUpdate=true;
        const string title="담백캡처 업데이트";
        try
        {
            var version=await UpdateIntegration.CheckAsync();
            if(exiting||capturing)return;
            if(!UpdateIntegration.IsNewer(Ui.Version,version))
            {
                MessageBox.Show($"최신 버전입니다. (v{Ui.Version})",title,MessageBoxButton.OK,MessageBoxImage.Information);
                return;
            }
            if(MessageBox.Show($"새 업데이트를 발견했습니다.\n현재 v{Ui.Version} → 최신 v{version}\n\n업데이트를 진행하시겠습니까?\n설치 후 담백캡처가 자동으로 다시 실행됩니다.",title,
                MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            if(capturing||exiting||settingsWindow!=null)return;
            foreach(var editor in Editors)if(!editor.ConfirmDiscard())return;
            UpdateIntegration.BeginUpdate(version);
            exiting=true;
            Application.Current.Shutdown();
        }
        catch(Exception ex)
        {
            Program.Log(ex);
            if(!exiting)MessageBox.Show($"업데이트를 진행할 수 없습니다.\n{ex.Message}\n\n담백캡처는 그대로 실행됩니다.",title,MessageBoxButton.OK,MessageBoxImage.Warning);
        }
        finally{checkingUpdate=false;}
    }
    public void Dispose(){hotkeys.Dispose();tray.Visible=false;tray.Icon?.Dispose();tray.ContextMenuStrip?.Dispose();tray.Dispose();try{Settings.Save();if(Settings.ClearHistoryOnExit)History.Clear();}catch(Exception ex){Program.Log(ex);}}
}
