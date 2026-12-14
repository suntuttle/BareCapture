using System;
using System.Drawing;
using System.Reflection;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BareCapture;
public static class AppIcon
{
    public static Icon Create()
    {
        using var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("CaptureTool.Assets.BareCapture.ico")??throw new InvalidOperationException("아이콘 리소스를 찾지 못했습니다.");
        using var icon=new Icon(stream);return (Icon)icon.Clone();
    }
    public static ImageSource Source()
    {using var icon=Create();var source=Imaging.CreateBitmapSourceFromHIcon(icon.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());source.Freeze();return source;}
}
