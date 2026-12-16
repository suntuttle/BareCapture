using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;

namespace BareCapture;
public static class UpdateIntegration
{
    public static string ProductRoot=>Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,".."));
    public static string Host
    {
        get
        {
            string launcher=Path.Combine(ProductRoot,"담백캡처.exe");
            // App-only updates must still work with the previous package layout.
            return File.Exists(launcher) ? launcher : Path.Combine(ProductRoot,"Launcher","BareCaptureLauncher.exe");
        }
    }
    public static string Updater=>Path.Combine(ProductRoot,"Updater","universal-updater.exe");
    public static bool IsManagedParent()
    {
        try { using var parent=Process.GetProcessById(ParentId(Environment.ProcessId));return string.Equals(parent.MainModule?.FileName,Updater,StringComparison.OrdinalIgnoreCase); }catch{return false;}
    }
    public static bool Enter(string[] args)
    {
        if(args.Contains("--updater-managed")&&IsManagedParent())return true;
        if(!File.Exists(Host)||!File.Exists(Updater)){MessageBox.Show("담백캡처.exe와 App, Updater 폴더를 함께 압축 해제해 주세요.","담백캡처 실행");return false;}
        var start=new ProcessStartInfo(Host){UseShellExecute=false,WorkingDirectory=ProductRoot};
        if(args.Contains("--tray"))start.ArgumentList.Add("--tray");
        Process.Start(start);return false;
    }
    internal static bool IsNewer(string current,string available)
    {
        var installed=Version.Parse(current);
        var latest=Version.Parse(available);
        return latest>installed;
    }

    public static async System.Threading.Tasks.Task<string> CheckAsync()
    {
        // Official check takes an exclusive lock and can recover a journal.
        // Give it an empty install root, never the live application directory.
        var temp=Directory.CreateTempSubdirectory("BareCapture-check-");
        try
        {
            temp.CreateSubdirectory("App");
            var config=Path.Combine(temp.CreateSubdirectory("Updater").FullName,"updater.config.json");
            var source=Path.Combine(ProductRoot,"Updater","updater.config.json");
            var settings=System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(source))!.AsObject();
            settings["installDir"]="../App";
            File.WriteAllText(config,settings.ToJsonString());
            var start=new ProcessStartInfo(Updater){UseShellExecute=false,CreateNoWindow=true,
                WorkingDirectory=temp.FullName,RedirectStandardOutput=true,RedirectStandardError=true};
            start.Environment["PYINSTALLER_RESET_ENVIRONMENT"]="1";
            start.ArgumentList.Add("check");
            start.ArgumentList.Add("--config");
            start.ArgumentList.Add(config);
            using var check=Process.Start(start)??throw new IOException("업데이트 확인을 시작하지 못했습니다.");
            var output=check.StandardOutput.ReadToEndAsync();
            var errors=check.StandardError.ReadToEndAsync();
            using var timeout=new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(60));
            try{await check.WaitForExitAsync(timeout.Token).ConfigureAwait(false);}
            catch(OperationCanceledException)
            {
                if(!check.HasExited)check.Kill(true);
                throw new TimeoutException("업데이트 확인 시간이 초과되었습니다.");
            }
            var reason=(await errors.ConfigureAwait(false)).Trim();
            if(check.ExitCode!=0)throw new IOException(reason.Length>0?reason[..Math.Min(350,reason.Length)]:$"업데이터 종료 코드 {check.ExitCode}");
            using var data=System.Text.Json.JsonDocument.Parse(await output.ConfigureAwait(false));
            return data.RootElement.GetProperty("version").GetString()??throw new InvalidDataException();
        }
        finally{try{temp.Delete(true);}catch(IOException){}catch(UnauthorizedAccessException){}}
    }
    public static void BeginUpdate(string version)
    {
        if(!File.Exists(Host))throw new FileNotFoundException("업데이트 런처가 없습니다.");
        var start=new ProcessStartInfo(Host){UseShellExecute=false,WorkingDirectory=ProductRoot};start.ArgumentList.Add("--update");
        start.Environment["PYINSTALLER_RESET_ENVIRONMENT"]="1";
        // Older launchers understand --headless and ignore --approved.
        start.ArgumentList.Add("--headless");
        start.ArgumentList.Add("--approved");
        start.ArgumentList.Add(version);
        int pid=Environment.ProcessId;
        for(int i=0;i<3;i++)
        {
            using var process=Process.GetProcessById(pid);
            if(i>0&&!string.Equals(process.MainModule?.FileName,Updater,StringComparison.OrdinalIgnoreCase))break;
            start.ArgumentList.Add("--wait");start.ArgumentList.Add($"{pid}:{process.StartTime.ToUniversalTime().Ticks}");pid=ParentId(pid);
        }
        _=Process.Start(start)??throw new InvalidOperationException("업데이트 런처를 실행하지 못했습니다.");
    }
    [StructLayout(LayoutKind.Sequential)] struct ProcessInfo {public IntPtr Reserved1,Peb,Reserved2,Reserved3,Pid,Parent;}
    [DllImport("ntdll.dll")] static extern int NtQueryInformationProcess(IntPtr handle,int infoClass,out ProcessInfo info,int size,out int returned);
    static int ParentId(int pid){using var p=Process.GetProcessById(pid);if(NtQueryInformationProcess(p.Handle,0,out var info,Marshal.SizeOf<ProcessInfo>(),out _)!=0)throw new InvalidOperationException("부모 프로세스를 확인하지 못했습니다.");return info.Parent.ToInt32();}
}
