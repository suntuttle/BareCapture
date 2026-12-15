using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Forms=System.Windows.Forms;

namespace BareCapture;
public sealed class SettingsWindow : Window
{
    public SettingsWindow(AppController app)
    {
        Title=Ui.Title+" · 환경설정";Icon=AppIcon.Source();Width=700;Height=610;MinWidth=650;MinHeight=550;WindowStartupLocation=WindowStartupLocation.CenterScreen;
        Style=Application.Current?.TryFindResource(typeof(Window)) as Style;
        var s=app.Settings.Clone();
        bool startupAtOpen=StartupRegistration.Enabled(Microsoft.Win32.Registry.CurrentUser);
        s.StartWithWindows=startupAtOpen;
        var root=new DockPanel{Margin=new Thickness(18)};Content=root;
        var heading=new StackPanel{Margin=new Thickness(4,0,0,20)};heading.Children.Add(new TextBlock{Text="환경설정",FontSize=20,FontWeight=FontWeights.SemiBold});heading.Children.Add(new TextBlock{Text="캡처부터 저장까지, 내 작업에 맞게.",Foreground=Ui.Muted,Margin=new Thickness(0,5,0,0)});DockPanel.SetDock(heading,Dock.Top);root.Children.Add(heading);
        var footer=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,14,0,0)};DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);
        TextBox? guideInput=null;
        footer.Children.Add(Ui.Button("저장",()=>app.Safe(()=>
        {
            try{if(guideInput==null||string.IsNullOrWhiteSpace(guideInput.Text))throw new FormatException();ColorConverter.ConvertFromString(guideInput.Text);s.GuideColor=guideInput.Text;}catch{MessageBox.Show(this,"십자선 색상을 #FF0000 같은 형식으로 입력해 주세요.");return;}
            if(!Path.IsPathFullyQualified(s.SavePath)){MessageBox.Show(this,"저장 위치에 전체 폴더 경로를 입력해 주세요.");return;}
            if(!s.OpenEditor&&!s.CopyAfterCapture&&!s.AutoSave){MessageBox.Show(this,"결과창, 클립보드 복사, 자동 저장 중 하나 이상을 선택해 주세요.");return;}
            if(app.ApplySettings(s,s.StartWithWindows!=startupAtOpen))Close();
        })));
        footer.Children.Add(Ui.Button("취소",Close));
        var navigation=new ListBox{Width=135,Margin=new Thickness(0,0,18,0)};DockPanel.SetDock(navigation,Dock.Left);root.Children.Add(navigation);
        var content=new ContentControl();root.Children.Add(new Border{Child=content,Background=Brushes.White,BorderBrush=Ui.Line,BorderThickness=new Thickness(1),Padding=new Thickness(20,12,20,12),CornerRadius=new CornerRadius(4)});
        void Page(string title,StackPanel panel){navigation.Items.Add(new ListBoxItem{Content=title,Tag=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto},Padding=new Thickness(8,10,8,10)});}
        navigation.SelectionChanged+=(_,_)=>{if(navigation.SelectedItem is ListBoxItem item)content.Content=item.Tag;};
        void Check(StackPanel p,string text,bool initial,Action<bool> changed){var c=new CheckBox{Content=text,IsChecked=initial,Margin=new Thickness(0,8,0,8)};c.Click+=(_,_)=>changed(c.IsChecked==true);p.Children.Add(c);}
        var general=new StackPanel();Page("일반 설정",general);
        Check(general,"실행할 때 영역 캡처 시작",s.CaptureOnLaunch,v=>s.CaptureOnLaunch=v);
        Check(general,"Windows 시작 시 자동 실행 (트레이)",s.StartWithWindows,v=>s.StartWithWindows=v);
        Check(general,"닫기 버튼을 누르면 트레이로 숨기기",s.CloseToTray,v=>s.CloseToTray=v);
        Check(general,"실행창 항상 위에 표시",s.Topmost,v=>s.Topmost=v);
        Check(general,"캡처 후 결과창 열기",s.OpenEditor,v=>s.OpenEditor=v);
        Check(general,"캡처 후 클립보드에 복사",s.CopyAfterCapture,v=>s.CopyAfterCapture=v);
        Check(general,"캡처 완료 알림 표시",s.NotifyAfterCapture,v=>s.NotifyAfterCapture=v);
        general.Children.Add(new TextBlock{Text="십자선 색상 (#RRGGBB)",Margin=new Thickness(0,12,0,4)});
        guideInput=new TextBox{Text=s.GuideColor,MaxLength=9};general.Children.Add(guideInput);
        var storage=new StackPanel();Page("저장 설정",storage);Check(storage,"자동 PNG 저장",s.AutoSave,v=>s.AutoSave=v);
        storage.Children.Add(new TextBlock{Text="저장 폴더",Margin=new Thickness(0,10,0,5)});
        var path=new TextBox{Text=s.SavePath};storage.Children.Add(path);path.TextChanged+=(_,_)=>s.SavePath=path.Text;
        storage.Children.Add(Ui.Button("폴더 선택",()=>{using var d=new Forms.FolderBrowserDialog();if(d.ShowDialog()==Forms.DialogResult.OK)path.Text=d.SelectedPath;}));
        storage.Children.Add(new TextBlock{Text="형식: PNG (무손실)\n파일명: 날짜_시간_밀리초_고유번호.png\n같은 시각의 캡처도 기존 파일을 덮어쓰지 않습니다.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,20,0,0)});
        var keys=new StackPanel();Page("단축키 설정",keys);keys.Children.Add(new TextBlock{Text="키 입력란을 클릭한 뒤 원하는 키를 누르세요.\n저장할 때 충돌을 검사합니다.",TextWrapping=TextWrapping.Wrap});
        for(int i=0;i<3;i++)
        {
            int index=i;keys.Children.Add(new TextBlock{Text=new[]{"직접지정","1:1 캡처","전체화면"}[i],Margin=new Thickness(0,20,0,8)});
            var row=new StackPanel{Orientation=Orientation.Horizontal};keys.Children.Add(row);
            foreach(var modifier in new[]{("Win",8u),("Ctrl",2u),("Shift",4u),("Alt",1u)})
            {var check=new CheckBox{Content=modifier.Item1,IsChecked=(s.Modifiers[i]&modifier.Item2)!=0,Margin=new Thickness(0,0,10,0)};check.Click+=(_,_)=>{if(check.IsChecked==true)s.Modifiers[index]|=modifier.Item2;else s.Modifiers[index]&=~modifier.Item2;};row.Children.Add(check);}
            var key=new TextBox{Text=((Forms.Keys)s.Keys[i]).ToString(),Width=80,IsReadOnly=true};row.Children.Add(key);
            key.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Tab)return;e.Handled=true;var k=e.Key==Key.System?e.SystemKey:e.Key;uint vk=(uint)KeyInterop.VirtualKeyFromKey(k);if(vk==0||vk is 16 or 17 or 18 or 91 or 92 or 160 or 161 or 162 or 163 or 164 or 165)return;s.Keys[index]=vk;key.Text=((Forms.Keys)vk).ToString();};
        }
        keys.Children.Add(new TextBlock{Text="PrintScreen은 기본 OFF입니다. 키 입력란에서 지정할 수 있으나 Windows 캡처 도구와 충돌할 수 있습니다.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,20,0,0)});
        var history=new StackPanel();Page("캡처목록 설정",history);
        history.Children.Add(new TextBlock{Text="최근 캡처 보관 수",Margin=new Thickness(0,8,0,8)});
        var count=new ComboBox{ItemsSource=new[]{10,20,50,100},SelectedItem=s.HistoryLimit};history.Children.Add(count);count.SelectionChanged+=(_,_)=>s.HistoryLimit=(int)count.SelectedItem;
        Check(history,"종료 시 최근 캡처 원본 파일 삭제",s.ClearHistoryOnExit,v=>s.ClearHistoryOnExit=v);
        history.Children.Add(new TextBlock{Text="최근 목록은 캡처 원본을 보관합니다. 편집 결과는 별도로 저장해 주세요. 아래 일괄 작업은 즉시 적용됩니다.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,15,0,15)});
        history.Children.Add(Ui.Button("모두 저장",()=>{using var d=new Forms.FolderBrowserDialog();if(d.ShowDialog()==Forms.DialogResult.OK)app.Safe(()=>{foreach(var item in app.History.Items)File.Copy(item.Path,Output.UniqueName(d.SelectedPath));MessageBox.Show(this,"최근 캡처 원본을 모두 저장했습니다.");});}));
        history.Children.Add(Ui.Button("모두 삭제",()=>{if(MessageBox.Show(this,"최근 캡처 원본 파일을 모두 삭제할까요?","캡처목록",MessageBoxButton.YesNo)==MessageBoxResult.Yes)app.Safe(()=>{app.History.Clear();foreach(var editor in app.Editors)editor.RefreshHistory();});}));
        navigation.SelectedIndex=0;
    }
}
