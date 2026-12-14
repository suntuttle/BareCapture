using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BareCapture;
public static class UiPreview
{
    // Render the real views without showing windows, registering hotkeys, or capturing the desktop.
    public static void Run()
    {
        string output=Path.Combine(Environment.CurrentDirectory,"previews");Directory.CreateDirectory(output);
        Environment.SetEnvironmentVariable("BARECAPTURE_DATA_DIR",Path.Combine(Environment.CurrentDirectory,".tools","preview-data"));
        var controller=new AppController(true,true);
        var drawing=new DrawingVisual();using(var dc=drawing.RenderOpen())
        {
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(249,247,242)),null,new Rect(0,0,650,360));
            dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(37,52,74)),null,new Rect(32,30,5,30));
            dc.DrawText(new FormattedText("필요한 순간만, 담백하게.",System.Globalization.CultureInfo.CurrentCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI"),25,Ui.Accent,1),new Point(50,28));
            for(int i=0;i<4;i++){dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(230,235,242)),null,new Rect(34,100+i*48,580-i*65,18));}
        }
        var sample=new RenderTargetBitmap(650,360,96,96,PixelFormats.Pbgra32);sample.Render(drawing);sample.Freeze();
        Render(controller.LauncherWindow,output,"launcher",625,160);
        Render(new EditorWindow(controller,sample),output,"editor",1100,720);
        Render(new SettingsWindow(controller),output,"settings",700,570);
    }
    static void Render(Window window,string folder,string name,double width,double height)
    {
        var content=(FrameworkElement)window.Content;window.Content=null;
        var root=new DockPanel{Width=width,Height=height,Background=new SolidColorBrush(Color.FromRgb(245,247,250))};
        var title=new Border{Background=Brushes.White,BorderBrush=Ui.Line,BorderThickness=new Thickness(0,0,0,1),Padding=new Thickness(12,8,12,8)};
        var row=new StackPanel{Orientation=Orientation.Horizontal};row.Children.Add(new Image{Source=AppIcon.Source(),Width=18,Height=18,Margin=new Thickness(0,0,8,0)});row.Children.Add(new TextBlock{Text=window.Title,FontSize=12,VerticalAlignment=VerticalAlignment.Center});title.Child=row;DockPanel.SetDock(title,Dock.Top);root.Children.Add(title);root.Children.Add(content);
        root.Measure(new Size(width,height));root.Arrange(new Rect(0,0,width,height));root.UpdateLayout();
        var result=new RenderTargetBitmap((int)width,(int)height,96,96,PixelFormats.Pbgra32);result.Render(root);
        string path=Path.Combine(folder,name+".png");using var stream=File.Create(path);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(result));encoder.Save(stream);
    }
}
