using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Forms=System.Windows.Forms;

namespace BareCapture;
public sealed class CaptureSession
{
    public ScreenSnapshot Snapshot {get;}
    public Int32Rect Selection {get;private set;}
    public Native.Point Pointer;
    Native.Point start;
    bool dragging,finished;
    public bool IsFinished=>finished;
    readonly bool square;
    readonly Action<BitmapSource?> completed;
    readonly List<OverlayWindow> windows=new();
    public CaptureSession(ScreenSnapshot snapshot,bool square,Color guide,Action<BitmapSource?> completed)
    { Snapshot=snapshot; this.square=square; this.completed=completed; foreach(var screen in Forms.Screen.AllScreens)windows.Add(new OverlayWindow(this,screen.Bounds,guide)); }
    public void Show() { Move(); foreach(var w in windows)w.Show(); windows[0].Activate(); }
    public void Start() { Native.GetCursorPos(out start); dragging=true; Move(); }
    public void Move()
    {
        Native.GetCursorPos(out Pointer);
        if(dragging) Selection=SelectionBetween();
        foreach(var w in windows)w.Refresh();
    }
    Int32Rect SelectionBetween()=>BareCapture.Selection.Between(start.X,start.Y,Pointer.X,Pointer.Y,Snapshot.Bounds,square||(Keyboard.Modifiers&ModifierKeys.Shift)!=0);
    public void Finish(bool cancel)
    {
        if(finished)return;
        if(!cancel) { Move(); if(!dragging||Selection.Width<1||Selection.Height<1){dragging=false;return;} }
        finished=true; BitmapSource? result=null;
        if(!cancel) { var r=Selection; r.X-=Snapshot.Bounds.X; r.Y-=Snapshot.Bounds.Y; result=PixelCoordinates.CopyRegion(Snapshot.Image,r); }
        foreach(var w in windows)w.Close(); windows.Clear(); completed(result);
    }
}
public sealed class OverlayWindow : Window
{
    readonly OverlaySurface surface;
    readonly CaptureSession session; readonly System.Drawing.Rectangle monitor; readonly Color guide; readonly BitmapSource background;
    public OverlayWindow(CaptureSession session,System.Drawing.Rectangle monitor,Color guide)
    {
        this.session=session; this.monitor=monitor; this.guide=guide;
        background=new CroppedBitmap(session.Snapshot.Image,new Int32Rect(monitor.X-session.Snapshot.Bounds.X,monitor.Y-session.Snapshot.Bounds.Y,monitor.Width,monitor.Height));
        WindowStyle=WindowStyle.None; ResizeMode=ResizeMode.NoResize; ShowInTaskbar=false; Topmost=true; Background=Brushes.Transparent; Cursor=Cursors.Cross;
        surface=new OverlaySurface(RenderOverlay);Content=surface;
        Title="담백캡처 영역 선택";
        RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.NearestNeighbor);
        void Position() { if(!Native.SetWindowPos(new WindowInteropHelper(this).Handle,new IntPtr(-1),monitor.X,monitor.Y,monitor.Width,monitor.Height,0x40))throw new System.ComponentModel.Win32Exception(); }
        SourceInitialized+=(_,_)=>Position(); Loaded+=(_,_)=>Position();
        MouseLeftButtonDown+=(_,_)=>{ CaptureMouse(); session.Start(); };
        MouseMove+=(_,_)=>session.Move();
        MouseLeftButtonUp+=(_,_)=>{ ReleaseMouseCapture(); session.Finish(false); };
        KeyDown+=(_,e)=>{ if(e.Key==Key.Escape)session.Finish(true); else session.Move(); };
        KeyUp+=(_,_)=>session.Move();
        Closing+=(_,e)=>{if(!session.IsFinished){e.Cancel=true;Dispatcher.BeginInvoke(()=>session.Finish(true));}};
    }
    public void Refresh()=>surface.InvalidateVisual();
    void RenderOverlay(DrawingContext dc)
    {
        if(ActualWidth<=0)return;
        var scale=PixelCoordinates.ToLocal(new Point(monitor.X+1,monitor.Y+1),new(monitor.X,monitor.Y,monitor.Width,monitor.Height),new(ActualWidth,ActualHeight));
        dc.PushTransform(new ScaleTransform(scale.X,scale.Y));
        var bounds=new Rect(0,0,monitor.Width,monitor.Height);
        var r=session.Selection; var local=new Rect(r.X-monitor.X,r.Y-monitor.Y,r.Width,r.Height);
        OverlaySurface.DrawBackdrop(dc,background,bounds,local);
        double x=session.Pointer.X-monitor.X,y=session.Pointer.Y-monitor.Y;
        var pen=new Pen(new SolidColorBrush(guide),1); dc.DrawLine(pen,new(0,y),new(monitor.Width,y)); dc.DrawLine(pen,new(x,0),new(x,monitor.Height));
        if(r.Width>0)dc.DrawRectangle(null,pen,local);
        if(bounds.Contains(new Point(x,y)))
        {
            var snap=session.Snapshot; int px=Math.Clamp(session.Pointer.X-snap.Bounds.X,0,snap.Image.PixelWidth-1),py=Math.Clamp(session.Pointer.Y-snap.Bounds.Y,0,snap.Image.PixelHeight-1);
            int cw=Math.Min(19,snap.Image.PixelWidth),ch=Math.Min(19,snap.Image.PixelHeight);
            int cx=Math.Clamp(px-cw/2,0,snap.Image.PixelWidth-cw),cy=Math.Clamp(py-ch/2,0,snap.Image.PixelHeight-ch);
            var sample=new CroppedBitmap(snap.Image,new(cx,cy,cw,ch));
            double mx=Math.Clamp(x+24,0,Math.Max(0,monitor.Width-160)),my=Math.Clamp(y+24,0,Math.Max(0,monitor.Height-200));
            dc.DrawRectangle(Brushes.White,new Pen(Brushes.DimGray,1),new(mx,my,152,192));
            dc.DrawImage(sample,new(mx+5,my+5,142,142));
            double crossX=mx+5+(px-cx+0.5)*142/cw,crossY=my+5+(py-cy+0.5)*142/ch;
            dc.DrawLine(pen,new(crossX-6,crossY),new(crossX+6,crossY)); dc.DrawLine(pen,new(crossX,crossY-6),new(crossX,crossY+6));
            var pixel=new byte[4]; snap.Image.CopyPixels(new(px,py,1,1),pixel,4,0);
            string text=$"#{pixel[2]:X2}{pixel[1]:X2}{pixel[0]:X2}\n{r.Width} × {r.Height}  Esc 취소";
            dc.DrawText(new FormattedText(text,System.Globalization.CultureInfo.CurrentCulture,FlowDirection.LeftToRight,new Typeface("Segoe UI"),12,Brushes.Black,1),new(mx+5,my+150));
        }
        dc.Pop();
    }
}
// Render on the content visual, not underneath Window's opaque control template.
public sealed class OverlaySurface : FrameworkElement
{
    readonly Action<DrawingContext> render;
    public OverlaySurface(Action<DrawingContext> render){this.render=render;}
    protected override void OnRender(DrawingContext dc){base.OnRender(dc);render(dc);}
    public static void DrawBackdrop(DrawingContext dc,BitmapSource image,Rect bounds,Rect selection)
    {
        dc.DrawImage(image,bounds);
        var shade=new CombinedGeometry(GeometryCombineMode.Exclude,new RectangleGeometry(bounds),new RectangleGeometry(selection));
        dc.DrawGeometry(new SolidColorBrush(Color.FromArgb(77,255,255,255)),null,shade);
    }
}
