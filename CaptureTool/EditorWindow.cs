using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Forms=System.Windows.Forms;

namespace BareCapture;
public sealed class EditorCanvas : FrameworkElement
{
    public EditorDocument Document;
    public string Tool="사각형";
    public Color Color=Colors.Red;
    public double Thickness=5;
    public Rect? Pending;
    public Guid? Selected;
    public Action? Changed;
    Point start; bool dragging; int handle=-1; Rect original;
    public EditorCanvas(EditorDocument document)
    {
        Document=document; Focusable=true; Cursor=Cursors.Cross;
        MouseLeftButtonDown+=(_,e)=>
        {
            Focus(); start=e.GetPosition(this); dragging=true; CaptureMouse(); handle=-1;
            if(Tool=="선택")
            {
                Selected=null; var crop=Document.State.Crop; var p=start+new Vector(crop.X,crop.Y);
                for(int i=Document.State.Annotations.Length-1;i>=0;i--) { var a=Document.State.Annotations[i]; var hit=a.Bounds; hit.Inflate(6,6); if(hit.Contains(p)) { Selected=a.Id; break; } }
                dragging=false; ReleaseMouseCapture();
            }
            else if(Tool=="자르기"&&Pending is Rect r)
            { var corners=new[]{r.TopLeft,r.TopRight,r.BottomRight,r.BottomLeft}; for(int i=0;i<4;i++)if((corners[i]-start).Length<10){handle=i;original=r;break;} }
            if(Tool!="선택"&&handle<0)Pending=null;
            InvalidateVisual();
        };
        MouseMove+=(_,e)=>UpdatePending(e.GetPosition(this));
        MouseLeftButtonUp+=(_,e)=>
        {
            if(!dragging)return;UpdatePending(e.GetPosition(this));dragging=false; ReleaseMouseCapture();
            if(Tool=="사각형" && Pending is Rect r) { r.Offset(Document.State.Crop.X,Document.State.Crop.Y); Document.Add(r,Color,Thickness); Pending=null; Changed?.Invoke(); }
            InvalidateVisual();
        };
        LostMouseCapture+=(_,_)=>{dragging=false;};
    }
    void UpdatePending(Point p)
    {
        if(!dragging)return;var anchor=start;
        if(handle>=0)anchor=new[]{original.BottomRight,original.BottomLeft,original.TopLeft,original.TopRight}[handle];
        var r=Selection.Between((int)anchor.X,(int)anchor.Y,(int)p.X,(int)p.Y,new(0,0,Document.State.Crop.Width,Document.State.Crop.Height),(Keyboard.Modifiers&ModifierKeys.Shift)!=0);
        Pending=new(r.X,r.Y,r.Width,r.Height);InvalidateVisual();
    }
    public void Refresh() { Width=Document.State.Crop.Width; Height=Document.State.Crop.Height; InvalidateVisual(); }
    public void ApplyCrop() { if(Pending is Rect r&&r.Width>=1&&r.Height>=1){Document.Crop(new((int)r.X,(int)r.Y,(int)r.Width,(int)r.Height));Pending=null;Changed?.Invoke();} }
    protected override void OnRender(DrawingContext dc)
    {
        var c=Document.State.Crop; dc.PushClip(new RectangleGeometry(new(0,0,c.Width,c.Height)));
        dc.DrawImage(Document.Original,new(-c.X,-c.Y,Document.Original.PixelWidth,Document.Original.PixelHeight));
        foreach(var a in Document.State.Annotations)
        { var r=a.Bounds; r.Offset(-c.X,-c.Y); dc.DrawRectangle(null,new Pen(new SolidColorBrush(a.Color),a.Thickness),r); if(a.Id==Selected) {r.Inflate(3,3);dc.DrawRectangle(null,new Pen(Brushes.DodgerBlue,1){DashStyle=DashStyles.Dash},r);} }
        if(Pending is Rect p)
        {
            dc.DrawRectangle(null,new Pen(Brushes.DodgerBlue,1){DashStyle=DashStyles.Dash},p);
            if(Tool=="자르기")foreach(var corner in new[]{p.TopLeft,p.TopRight,p.BottomRight,p.BottomLeft})dc.DrawRectangle(Brushes.White,new Pen(Brushes.DodgerBlue,1),new(corner.X-4,corner.Y-4,8,8));
        }
        dc.Pop();
    }
}
public sealed class EditorWindow : Window
{
    readonly AppController controller; EditorDocument document; readonly EditorCanvas canvas;
    readonly TextBlock status=new(); readonly ListBox history=new(); double zoom=1;
    readonly Dictionary<string,Button> buttons=new();DocumentState? exportedState;
    public EditorWindow(AppController controller,BitmapSource image)
    {
        this.controller=controller; document=new(image); canvas=new(document); canvas.Changed=Refresh;
        Title=Ui.Title+" · 편집";Icon=AppIcon.Source();Width=1100; Height=760;MinWidth=820;MinHeight=520;
        Style=Application.Current?.TryFindResource(typeof(Window)) as Style;
        exportedState=document.State;
        var root=new DockPanel(); Content=root;
        var ribbons=new StackPanel{Background=Brushes.White};var ribbonFrame=new Border{Child=ribbons,BorderBrush=Ui.Line,BorderThickness=new Thickness(0,0,0,1)};DockPanel.SetDock(ribbonFrame,Dock.Top);root.Children.Add(ribbonFrame);
        var toolbar=new WrapPanel{Margin=new Thickness(8,5,8,5)};ribbons.Children.Add(toolbar);
        void Button(string text,Action action){var b=Ui.ToolButton(text,()=>controller.Safe(action));buttons[text]=b;toolbar.Children.Add(b);}
        Button("새 캡처",controller.ShowLauncher); Button("저장",Save); Button("복사",()=>controller.Copy(ImageRenderer.Flatten(document))); Button("환경설정",controller.ShowSettings);
        Button("업데이트 확인",controller.RequestUpdate);
        Button("실행 취소",()=>{document.Undo();canvas.Pending=null;Refresh();}); Button("다시 실행",()=>{document.Redo();canvas.Pending=null;Refresh();});
        Button("초기화",()=>{if(MessageBox.Show(this,"모든 편집 내용을 초기화할까요?","초기화",MessageBoxButton.YesNo)==MessageBoxResult.Yes){document.Reset();canvas.Pending=null;Refresh();}});
        toolbar=new WrapPanel{Margin=new Thickness(8,3,8,6),Background=new SolidColorBrush(Color.FromRgb(247,249,252))};ribbons.Children.Add(toolbar);
        foreach(var tool in new[]{"선택","자르기","사각형"})Button(tool,()=>{canvas.Tool=tool;canvas.Pending=null;Refresh();});
        Button("자르기 적용",canvas.ApplyCrop); Button("도형 삭제",Delete);
        var palette=new ComboBox{Width=85,Margin=new Thickness(3),ToolTip="사각형 색상"};
        foreach(var color in new[]{("빨강",Colors.Red),("노랑",Colors.Yellow),("파랑",Colors.Blue),("초록",Colors.Green),("검정",Colors.Black),("흰색",Colors.White)})palette.Items.Add(new ComboBoxItem{Content=color.Item1,Tag=color.Item2});
        palette.SelectionChanged+=(_,_)=>{if(palette.SelectedItem is ComboBoxItem item){canvas.Color=(Color)item.Tag;controller.Settings.RectangleColor=canvas.Color.ToString();Refresh();}};toolbar.Children.Add(palette);
        Button("사용자 색",()=>{using var dialog=new Forms.ColorDialog{Color=System.Drawing.Color.FromArgb(canvas.Color.R,canvas.Color.G,canvas.Color.B),FullOpen=true};if(dialog.ShowDialog()==Forms.DialogResult.OK){canvas.Color=Color.FromRgb(dialog.Color.R,dialog.Color.G,dialog.Color.B);controller.Settings.RectangleColor=canvas.Color.ToString();palette.SelectedIndex=-1;Refresh();}});
        toolbar.Children.Add(new TextBlock{Text="두께(px)",VerticalAlignment=VerticalAlignment.Center});
        var thickness=new ComboBox{Width=55,ItemsSource=Enumerable.Range(1,20),SelectedItem=controller.Settings.StrokeWidth,Margin=new Thickness(3)};
        thickness.SelectionChanged+=(_,_)=>{if(thickness.SelectedItem is int value){canvas.Thickness=value;controller.Settings.StrokeWidth=value;}};toolbar.Children.Add(thickness);
        canvas.Color=(Color)ColorConverter.ConvertFromString(controller.Settings.RectangleColor);canvas.Thickness=controller.Settings.StrokeWidth;
        palette.SelectedItem=palette.Items.Cast<ComboBoxItem>().FirstOrDefault(item=>(Color)item.Tag==canvas.Color);
        var bottom=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(10,4,10,4)};var bottomFrame=new Border{Child=bottom,Background=Brushes.White,BorderBrush=Ui.Line,BorderThickness=new Thickness(0,1,0,0)};DockPanel.SetDock(bottomFrame,Dock.Bottom);root.Children.Add(bottomFrame);status.VerticalAlignment=VerticalAlignment.Center;status.Foreground=Ui.Muted;bottom.Children.Add(status);
        var levels=new ComboBox{ItemsSource=new[]{25,50,75,100,125,150,200},SelectedItem=100,Width=75};bottom.Children.Add(levels);
        levels.SelectionChanged+=(_,_)=>{zoom=(int)levels.SelectedItem/100d;UpdateZoom();};
        bottom.Children.Add(new TextBlock{Text="%",VerticalAlignment=VerticalAlignment.Center});
        bottom.Children.Add(Ui.Button("원본 크기",()=>{levels.SelectedItem=100;UpdateZoom();}));
        Loaded+=(_,_)=>UpdateZoom();DpiChanged+=(_,_)=>UpdateZoom();
        var sidebar=new DockPanel{Width=190,Margin=new Thickness(10)};var sideFrame=new Border{Child=sidebar,Background=Brushes.White,BorderBrush=Ui.Line,BorderThickness=new Thickness(1,0,0,0)};DockPanel.SetDock(sideFrame,Dock.Right);root.Children.Add(sideFrame);
        var label=new TextBlock{Text="최근 캡처",FontWeight=FontWeights.SemiBold,Margin=new Thickness(5,6,5,10)};DockPanel.SetDock(label,Dock.Top);sidebar.Children.Add(label);sidebar.Children.Add(history);
        history.SelectionChanged+=(_,_)=>{if(history.SelectedItem is ListBoxItem row&&row.Tag is HistoryItem h)controller.Safe(()=>ReplaceImage(Output.Load(h.Path)));};
        root.Children.Add(new ScrollViewer{HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=canvas,Padding=new Thickness(18),Background=new SolidColorBrush(Color.FromRgb(230,235,242))});
        PreviewKeyDown+=(_,e)=>
        {
            bool ctrl=(Keyboard.Modifiers&ModifierKeys.Control)!=0; Action? action=null;
            if(ctrl)action=e.Key switch{Key.C=>()=>controller.Copy(ImageRenderer.Flatten(document)),Key.S=>Save,Key.Z=>()=>{document.Undo();canvas.Pending=null;Refresh();},Key.Y=>()=>{document.Redo();canvas.Pending=null;Refresh();},_=>null};
            else action=e.Key switch{Key.Enter=>canvas.ApplyCrop,Key.Escape=>()=>{canvas.Pending=null;Refresh();},Key.Delete=>Delete,_=>null};
            if(action!=null){e.Handled=true;controller.Safe(action);}
        };
        Closing+=(_,e)=>{if(!controller.Exiting&&!ConfirmDiscard())e.Cancel=true;};
        Closed+=(_,_)=>controller.Editors.Remove(this);Refresh();RefreshHistory();
    }
    void UpdateZoom(){var dpi=VisualTreeHelper.GetDpi(this);canvas.LayoutTransform=new ScaleTransform(zoom/dpi.DpiScaleX,zoom/dpi.DpiScaleY);Refresh();}
    public bool ConfirmDiscard()
    {
        if(ReferenceEquals(exportedState,document.State))return true;
        var answer=MessageBox.Show(this,"편집 내용을 PNG로 저장할까요?\n아니요를 선택하면 편집 내용이 사라집니다. 캡처 원본은 최근 목록에 남습니다.","편집 내용 저장",MessageBoxButton.YesNoCancel,MessageBoxImage.Question);
        if(answer==MessageBoxResult.Cancel)return false;if(answer==MessageBoxResult.No)return true;
        try{Save();return ReferenceEquals(exportedState,document.State);}catch(Exception ex){Program.Log(ex);MessageBox.Show(this,"파일을 저장하지 못했습니다.");return false;}
    }
    public void ReplaceImage(BitmapSource image)
    {if(!ConfirmDiscard())return;document=new(image);exportedState=document.State;canvas.Document=document;canvas.Pending=null;canvas.Selected=null;Refresh();}
    void Delete(){if(canvas.Selected is Guid id){document.Delete(id);canvas.Selected=null;Refresh();}}
    void Refresh()
    {
        canvas.Refresh();status.Text=$" {document.State.Crop.Width} × {document.State.Crop.Height} px   ·   {canvas.Tool}   ·   확대 ";
        if(buttons.TryGetValue("실행 취소",out var undo))undo.IsEnabled=document.CanUndo;
        if(buttons.TryGetValue("다시 실행",out var redo))redo.IsEnabled=document.CanRedo;
        foreach(var tool in new[]{"선택","자르기","사각형"})if(buttons.TryGetValue(tool,out var button)){button.Background=canvas.Tool==tool?new SolidColorBrush(Color.FromRgb(231,239,255)):Brushes.White;button.BorderBrush=canvas.Tool==tool?Ui.Accent:Ui.Line;}
        if(buttons.TryGetValue("사용자 색",out var color)){color.ToolTip=canvas.Color.ToString();if(color.Content is StackPanel panel&&panel.Children[0] is Viewbox box&&box.Child is System.Windows.Shapes.Path glyph){glyph.Stroke=new SolidColorBrush(canvas.Color);glyph.Fill=new SolidColorBrush(canvas.Color);}}
    }
    public void RefreshHistory()
    {
        history.Items.Clear();int index=0;
        foreach(var h in controller.History.Items)
        {
            var tile=new StackPanel();tile.Children.Add(new Border{Child=new Image{Source=h.Thumbnail,MaxWidth=155,MaxHeight=110,Stretch=Stretch.Uniform},Background=new SolidColorBrush(Color.FromRgb(244,247,251)),Padding=new Thickness(5),BorderBrush=Ui.Line,BorderThickness=new Thickness(1)});
            tile.Children.Add(new TextBlock{Text=$"캡처 {++index:00} · 원본",Foreground=Ui.Muted,FontSize=11,Margin=new Thickness(0,7,0,0)});
            history.Items.Add(new ListBoxItem{Tag=h,Content=tile,ToolTip=h.ToString()});
        }
    }
    void Save()
    {
        var dialog=new Microsoft.Win32.SaveFileDialog{Filter="PNG 이미지|*.png",FileName=DateTime.Now.ToString("yyyy-MM-dd_HHmmss")+".png",InitialDirectory=controller.Settings.SavePath};
        if(dialog.ShowDialog(this)==true)
        { // Save dialog handles overwrite confirmation; encode to a sibling first.
            string temp=dialog.FileName+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{Output.Save(ImageRenderer.Flatten(document),temp);System.IO.File.Move(temp,dialog.FileName,true);exportedState=document.State;}finally{if(System.IO.File.Exists(temp))System.IO.File.Delete(temp);}
        }
    }
}
