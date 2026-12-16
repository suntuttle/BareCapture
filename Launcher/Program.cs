using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;

namespace BareCaptureLauncher;
public static class Program
{
    static string Root=>AppContext.BaseDirectory;
    static bool headless;
    [STAThread] public static int Main(string[] args)
    {
        headless=args.Contains("--headless");
        try {return Execute(args).GetAwaiter().GetResult();}
        catch(Exception){Notify("업데이트 또는 실행을 완료하지 못했습니다. 앱을 종료한 뒤 다시 시도하세요. 설치 폴더의 Updater와 App을 함께 유지해 주세요.");return 1;}
    }
    static async Task<int> Execute(string[] args)
    {
        // This launcher only sequences official CLI calls; it never downloads or installs files.
        for(int i=0;i<args.Length;i++)if(args[i]=="--wait")
        {
            var identity=args[++i].Split(':');try
            {
                using var p=Process.GetProcessById(int.Parse(identity[0]));
                if(p.StartTime.ToUniversalTime().Ticks==long.Parse(identity[1])){using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(120));await p.WaitForExitAsync(timeout.Token);}
            }catch(ArgumentException){}
        }
        bool tray=args.Contains("--tray");
        if(!args.Contains("--update"))return (await Cli("run",tray)).Code;
        int approved=Array.IndexOf(args,"--approved");
        if(approved>=0 && headless && args.Contains("--wait"))
        {
            string tag="v"+Version.Parse(args[approved+1]);
            var result=await Cli("update",false,true,tag);
            if(result.Code!=0)
            {
                MessageBox.Show("업데이트를 완료하지 못했습니다. 기존 앱을 다시 실행합니다.\n"+result.Error,"담백캡처 업데이트");
                await Cli("run",false);
            }
            return result.Code;
        }
        var check=await Cli("check",false);
        if(check.Code!=0)
        {
            Notify("업데이트 확인에 실패했습니다. 네트워크·서명·접근 권한 또는 실행 잠금을 확인하세요. 업데이트는 적용하지 않고 기존 앱을 실행합니다.");
            await Cli("run",false);return 1; // Failure remains failure even when the old app can run.
        }
        using var json=JsonDocument.Parse(check.Out);string version=json.RootElement.GetProperty("version").GetString()??"?";
        if(!headless&&MessageBox.Show($"서명된 최신 배포: v.{version}\n업데이트를 적용하고 담백캡처를 다시 실행할까요?","담백캡처 업데이트",MessageBoxButton.YesNo,MessageBoxImage.Information)!=MessageBoxResult.Yes)return (await Cli("run",false)).Code;
        var update=await Cli("update",false,true);
        if(update.Code!=0)
        {
            Notify("업데이트 또는 재실행에 실패했습니다. 성공으로 처리하지 않았습니다. 기존 앱은 실행.cmd로 열 수 있습니다. 복구가 필요하면 업데이트-복구.cmd를 사용하세요.");
        }
        return update.Code;
    }
    static async Task<(int Code,string Out,string Error)> Cli(string command,bool tray,bool restart=false,string? tag=null)
    {
        var info=new ProcessStartInfo(Path.Combine(Root,"Updater","universal-updater.exe")){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,WorkingDirectory=Root};
        info.ArgumentList.Add(command);info.ArgumentList.Add("--config");info.ArgumentList.Add(Path.Combine(Root,"Updater","updater.config.json"));if(restart)info.ArgumentList.Add("--restart");
        if(tag!=null){info.ArgumentList.Add("--tag");info.ArgumentList.Add(tag);}
        info.Environment["PYINSTALLER_RESET_ENVIRONMENT"]="1";
        if(tray)info.Environment["BARECAPTURE_START_TRAY"]="1";else info.Environment.Remove("BARECAPTURE_START_TRAY");
        using var process=Process.Start(info)??throw new InvalidOperationException();
        var stdout=process.StandardOutput.ReadToEndAsync();var stderr=process.StandardError.ReadToEndAsync();await process.WaitForExitAsync();var output=await stdout;var error=(await stderr).Trim();
        if(command=="run"&&process.ExitCode!=0)Notify("앱이 이미 실행 중이거나 업데이트 작업 중입니다. 트레이를 확인하세요. 반복되면 설치 폴더를 확인해 주세요.");
        return(process.ExitCode,output,error[..Math.Min(error.Length,350)]);
    }
    static void Notify(string message){if(!headless)MessageBox.Show(message,"담백캡처",MessageBoxButton.OK,MessageBoxImage.Information);}
}
