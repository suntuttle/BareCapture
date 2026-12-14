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
    public static string Host=>Path.Combine(ProductRoot,"Launcher","BareCaptureLauncher.exe");
    public static string Updater=>Path.Combine(ProductRoot,"Updater","universal-updater.exe");
    public static bool IsManagedParent()
    {
        try { using var parent=Process.GetProcessById(ParentId(Environment.ProcessId));return string.Equals(parent.MainModule?.FileName,Updater,StringComparison.OrdinalIgnoreCase); }catch{return false;}
    }
    public static bool Enter(string[] args)
    {
        if(args.Contains("--updater-managed")&&IsManagedParent())return true;
        if(!File.Exists(Host)||!File.Exists(Updater)){MessageBox.Show("배포 폴더의 Launcher·Updater·App 폴더를 함께 유지해 주세요. 실행.cmd로 시작할 수 있습니다.","담백캡처 실행");return false;}
        var start=new ProcessStartInfo(Host){UseShellExecute=false,WorkingDirectory=ProductRoot};
        if(args.Contains("--tray"))start.ArgumentList.Add("--tray");
        Process.Start(start);return false;
    }
    public static void BeginUpdate()
    {
        if(!File.Exists(Host))throw new FileNotFoundException("업데이트 런처가 없습니다.");
        var start=new ProcessStartInfo(Host){UseShellExecute=false,WorkingDirectory=ProductRoot};start.ArgumentList.Add("--update");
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
