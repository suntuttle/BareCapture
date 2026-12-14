using System;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace BareCapture;
public static class Ui
{
    public static string Version=>Assembly.GetExecutingAssembly().GetName().Version?.ToString(3)??"1.0.3";
    public static string Title=>"담백캡처 v."+Version;
    public static readonly Brush Accent=new SolidColorBrush(Color.FromRgb(53,105,200));
    public static readonly Brush Muted=new SolidColorBrush(Color.FromRgb(110,124,145));
    public static readonly Brush Line=new SolidColorBrush(Color.FromRgb(220,227,236));
    public static void Install(Application app)=>app.Resources.MergedDictionaries.Add(new ResourceDictionary{Source=new Uri("/CaptureTool;component/Theme.xaml",UriKind.Relative)});
    public static Button Button(string title,Action action)
    {var b=new Button{Content=title,Padding=new Thickness(10,7,10,7),Margin=new Thickness(3)};b.Click+=(_,_)=>action();return b;}
    public static FrameworkElement Icon(string name,double size=20)
    {
        string data=name switch
        {
            "새 캡처"=>"M4,8 L4,4 8,4 M16,4 L20,4 20,8 M20,16 L20,20 16,20 M8,20 L4,20 4,16 M8,12 L16,12 M12,8 L12,16",
            "직접지정"=>"M8,3 L3,3 3,8 M16,3 L21,3 21,8 M21,16 L21,21 16,21 M8,21 L3,21 3,16 M12,7 L12,17 M7,12 L17,12",
            "1:1"=>"M4,4 L20,4 20,20 4,20 Z M9,9 L10,8 10,16 M14,9 L15,8 15,16",
            "전체화면"=>"M3,4 L21,4 21,17 3,17 Z M8,21 L16,21 M12,17 L12,21",
            "캡처목록"=>"M4,4 L10,4 10,10 4,10 Z M14,4 L20,4 20,10 14,10 Z M4,14 L10,14 10,20 4,20 Z M14,14 L20,14 20,20 14,20 Z",
            "환경설정"=>"M4,6 L20,6 M4,12 L20,12 M4,18 L20,18 M8,3 L8,9 M16,9 L16,15 M10,15 L10,21",
            "종료"=>"M12,3 L12,12 M6,6 C-2,14 7,24 15,20 C22,17 22,10 18,6",
            "저장"=>"M4,3 L17,3 21,7 21,21 3,21 3,3 Z M7,3 L7,9 16,9 16,3 M7,21 L7,14 17,14 17,21",
            "복사"=>"M8,8 L21,8 21,21 8,21 Z M16,5 L16,3 3,3 3,16 5,16",
            "실행 취소"=>"M8,5 L3,10 8,15 M3,10 L15,10 C23,10 22,20 14,20",
            "다시 실행"=>"M16,5 L21,10 16,15 M21,10 L9,10 C1,10 2,20 10,20",
            "초기화"=>"M4,4 L4,10 10,10 M4,10 C5,-1 22,1 21,13 C20,23 7,24 4,17",
            "선택"=>"M5,3 L5,20 10,15 14,22 17,20 13,14 20,13 Z",
            "자르기"=>"M6,2 L6,18 22,18 M2,6 L18,6 18,22",
            "사각형"=>"M4,5 L20,5 20,19 4,19 Z",
            "자르기 적용"=>"M4,12 L10,18 21,5",
            "도형 삭제"=>"M4,6 L20,6 M9,3 L15,3 M6,6 L7,21 17,21 18,6 M10,10 L10,17 M14,10 L14,17",
            "사용자 색"=>"M12,3 C9,7 5,11 5,15 C5,24 20,24 19,15 C19,11 15,7 12,3 Z",
            _=>"M4,4 L20,4 20,20 4,20 Z"
        };
        return new Viewbox{Width=size,Height=size,Child=new Path{Data=Geometry.Parse(data),Stroke=Accent,StrokeThickness=1.6,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round,Width=24,Height=24,Stretch=Stretch.Uniform}};
    }
    public static Button ToolButton(string title,Action action,bool large=false)
    {
        var content=new StackPanel{Orientation=Orientation.Vertical};content.Children.Add(Icon(title,large?24:20));
        content.Children.Add(new TextBlock{Text=title,Margin=new Thickness(0,6,0,0),HorizontalAlignment=HorizontalAlignment.Center,FontSize=12});
        var b=Button(title,action);b.Content=content;b.MinWidth=large?76:62;b.Padding=new Thickness(9,9,9,8);b.ToolTip=title;
        System.Windows.Automation.AutomationProperties.SetName(b,title);return b;
    }
    public static UIElement Divider()=>new Border{Width=1,Background=Line,Margin=new Thickness(7,8,7,8)};
    public static FrameworkElement Launcher(Action capture,Action square,Action full,Action history,Action settings,Action exit,Action? update=null)
    {
        var root=new StackPanel{Background=Brushes.White};var panel=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(10,8,10,8)};root.Children.Add(panel);
        var primary=ToolButton("직접지정",capture,true);primary.Background=new SolidColorBrush(Color.FromRgb(231,239,255));primary.BorderBrush=Accent;panel.Children.Add(primary);panel.Children.Add(ToolButton("1:1",square,true));panel.Children.Add(ToolButton("전체화면",full,true));panel.Children.Add(Divider());
        panel.Children.Add(ToolButton("캡처목록",history,true));panel.Children.Add(ToolButton("환경설정",settings,true));panel.Children.Add(ToolButton("종료",exit,true));
        if(update!=null)panel.Children.Insert(panel.Children.Count-1,ToolButton("업데이트 확인",update,true));
        var note=new Border{BorderBrush=Line,BorderThickness=new Thickness(0,1,0,0),Background=new SolidColorBrush(Color.FromRgb(247,249,252)),Padding=new Thickness(16,7,16,7)};
        note.Child=new TextBlock{Text="영역을 선택하고, 필요한 만큼만 담백하게.",Foreground=Muted,FontSize=11};root.Children.Add(note);return root;
    }
}
