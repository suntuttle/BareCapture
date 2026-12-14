using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BareCapture;

public static class Selection
{
    // All coordinates are physical image pixels, including negative desktop origins.
    public static Int32Rect Between(int ax, int ay, int bx, int by, Int32Rect bounds, bool square)
    {
        ax = Math.Clamp(ax, bounds.X, bounds.X + bounds.Width); ay = Math.Clamp(ay, bounds.Y, bounds.Y + bounds.Height);
        bx = Math.Clamp(bx, bounds.X, bounds.X + bounds.Width); by = Math.Clamp(by, bounds.Y, bounds.Y + bounds.Height);
        int dx = bx - ax, dy = by - ay;
        if (square)
        {
            int sx = dx < 0 ? -1 : 1, sy = dy < 0 ? -1 : 1;
            int length = Math.Max(Math.Abs(dx), Math.Abs(dy));
            length = Math.Min(length, sx > 0 ? bounds.X + bounds.Width - ax : ax - bounds.X);
            length = Math.Min(length, sy > 0 ? bounds.Y + bounds.Height - ay : ay - bounds.Y);
            bx = ax + sx * length; by = ay + sy * length;
        }
        return new Int32Rect(Math.Min(ax,bx), Math.Min(ay,by), Math.Abs(bx-ax), Math.Abs(by-ay));
    }
}
public static class PixelCoordinates
{
    public static Point ToLocal(Point desktop, Int32Rect monitor, Size logicalSize) =>
        new((desktop.X-monitor.X)*logicalSize.Width/monitor.Width,(desktop.Y-monitor.Y)*logicalSize.Height/monitor.Height);
    public static Point ToDesktop(Point local, Int32Rect monitor, Size logicalSize) =>
        new(monitor.X+local.X*monitor.Width/logicalSize.Width,monitor.Y+local.Y*monitor.Height/logicalSize.Height);
    // Materialize only the selected pixels so an editor never retains the full desktop snapshot.
    public static BitmapSource CopyRegion(BitmapSource source, Int32Rect region)
    {
        int stride=checked((region.Width*source.Format.BitsPerPixel+7)/8);
        var pixels=new byte[checked(stride*region.Height)];source.CopyPixels(region,pixels,stride,0);
        var copy=BitmapSource.Create(region.Width,region.Height,96,96,source.Format,source.Palette,pixels,stride);copy.Freeze();return copy;
    }
}
public sealed record RectangleAnnotation(Guid Id, Rect Bounds, Color Color, double Thickness);
public sealed record DocumentState(Int32Rect Crop, RectangleAnnotation[] Annotations);
public sealed class EditorDocument
{
    public BitmapSource Original { get; }
    public DocumentState State { get; private set; }
    readonly List<DocumentState> undo = new(); readonly Stack<DocumentState> redo = new();
    public bool CanUndo => undo.Count > 0; public bool CanRedo => redo.Count > 0;
    public EditorDocument(BitmapSource image) { Original=image; Original.Freeze(); State=new(new(0,0,image.PixelWidth,image.PixelHeight), Array.Empty<RectangleAnnotation>()); }
    void Commit(DocumentState next) { undo.Add(State); if(undo.Count>50) undo.RemoveAt(0); redo.Clear(); State=next; }
    public void Add(Rect bounds, Color color, double thickness)
    {
        if(bounds.Width<1 || bounds.Height<1) return;
        Commit(State with { Annotations=State.Annotations.Append(new RectangleAnnotation(Guid.NewGuid(),bounds,color,Math.Clamp(thickness,1,20))).ToArray() });
    }
    public void Delete(Guid id) => Commit(State with { Annotations=State.Annotations.Where(a=>a.Id!=id).ToArray() });
    public void Crop(Int32Rect relative)
    {
        var c=State.Crop;
        if(relative.Width<1 || relative.Height<1 || relative.X<0 || relative.Y<0 || relative.X+relative.Width>c.Width || relative.Y+relative.Height>c.Height) throw new ArgumentOutOfRangeException(nameof(relative));
        Commit(State with { Crop=new(c.X+relative.X,c.Y+relative.Y,relative.Width,relative.Height) });
    }
    public void Reset() => Commit(new(new(0,0,Original.PixelWidth,Original.PixelHeight),Array.Empty<RectangleAnnotation>()));
    public void Undo() { if(!CanUndo)return; redo.Push(State); State=undo[^1]; undo.RemoveAt(undo.Count-1); }
    public void Redo() { if(!CanRedo)return; undo.Add(State); State=redo.Pop(); }
}
public static class ImageRenderer
{
    public static BitmapSource Flatten(EditorDocument document)
    {
        var c=document.State.Crop; var visual=new DrawingVisual();
        using(var dc=visual.RenderOpen())
        {
            dc.PushClip(new RectangleGeometry(new Rect(0,0,c.Width,c.Height)));
            dc.DrawImage(document.Original,new Rect(-c.X,-c.Y,document.Original.PixelWidth,document.Original.PixelHeight));
            foreach(var a in document.State.Annotations)
            { var r=a.Bounds; r.Offset(-c.X,-c.Y); dc.DrawRectangle(null,new Pen(new SolidColorBrush(a.Color),a.Thickness),r); }
            dc.Pop();
        }
        var result=new RenderTargetBitmap(c.Width,c.Height,96,96,PixelFormats.Pbgra32); result.Render(visual); result.Freeze(); return result;
    }
}
