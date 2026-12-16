using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BareCapture;
public static class SelfTests
{
    public static int Run()
    {
        int tests=0;var report=new System.Text.StringBuilder();
        void Assert(bool value,string name){if(!value)throw new Exception(name);tests++;report.AppendLine("PASS "+name);}
        try
        {
            string testPath=@"Software\BareCaptureTests-"+Guid.NewGuid().ToString("N");
            var user=Microsoft.Win32.Registry.CurrentUser;
            try
            {
                using var root=user.CreateSubKey(testPath);
                using var approval=root.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run");
                StartupRegistration.Save(root,true,"test --tray",()=>{});
                approval.SetValue("BareCapture",new byte[]{1,0,0,0,1,0,0,0,0,0,0,0});
                Assert(!StartupRegistration.Enabled(root),"Windows disabled startup overrides saved preference");
                try{StartupRegistration.Save(root,true,"test --tray",()=>throw new IOException());}catch(IOException){}
                Assert(!StartupRegistration.Enabled(root),"failed save restores Windows preference");
                StartupRegistration.Save(root,true,"test --tray",()=>{});
                Assert(StartupRegistration.Enabled(root),"explicit enable clears disabled startup");
                StartupRegistration.Save(root,false,"test --tray",()=>{});
                Assert(!StartupRegistration.Enabled(root),"disable removes startup command");
            }
            finally{user.DeleteSubKeyTree(testPath,false);}
            Assert(!UpdateIntegration.IsNewer("1.1.2","1.1.2"),"same version stays open");
            Assert(!UpdateIntegration.IsNewer("1.1.2","1.1.1"),"older release ignored");
            Assert(UpdateIntegration.IsNewer("1.1.9","1.1.10"),"numeric patch comparison");
            Assert(AppIcon.Source() is BitmapSource,"embedded application icon loads");
            var black=BitmapSource.Create(20,20,96,96,PixelFormats.Bgr32,null,new byte[20*20*4],20*4);
            var overlay=new OverlaySurface(dc=>OverlaySurface.DrawBackdrop(dc,black,new Rect(0,0,20,20),new Rect(5,5,10,10))){Width=20,Height=20};
            overlay.Measure(new Size(20,20));overlay.Arrange(new Rect(0,0,20,20));overlay.UpdateLayout();
            var overlayImage=new RenderTargetBitmap(20,20,96,96,PixelFormats.Pbgra32);overlayImage.Render(overlay);
            var shadePixel=new byte[4];overlayImage.CopyPixels(new Int32Rect(1,1,1,1),shadePixel,4,0);
            Assert(shadePixel[0]==77&&shadePixel[1]==77&&shadePixel[2]==77,"overlay content surface renders white 30 percent");
            overlayImage.CopyPixels(new Int32Rect(10,10,1,1),shadePixel,4,0);
            Assert(shadePixel[0]==0&&shadePixel[1]==0&&shadePixel[2]==0,"overlay selected region remains undimmed");
            black.CopyPixels(new Int32Rect(1,1,1,1),shadePixel,4,0);
            Assert(shadePixel[0]==0&&shadePixel[1]==0&&shadePixel[2]==0,"overlay does not alter captured source pixels");
            Assert(Selection.Between(100,100,600,500,new(0,0,1920,1080),false)==new Int32Rect(100,100,500,400),"free region 500x400");
            Assert(Selection.Between(100,100,500,300,new(0,0,1920,1080),true)==new Int32Rect(100,100,400,400),"square 400x400");
            Assert(Selection.Between(-100,100,-500,300,new(-1920,0,3840,1080),true)==new Int32Rect(-500,100,400,400),"negative monitor reverse square");
            var edge=Selection.Between(1900,100,1920,1000,new(0,0,1920,1080),true);Assert(edge.Width==20&&edge.Height==20,"square clamped at edge");
            for(int x=-2000;x<2100;x+=173)for(int y=-100;y<1300;y+=191){var r=Selection.Between(-1900,10,x,y,new(-1920,0,3840,1080),true);if(r.Width!=r.Height||r.X < -1920||r.Y<0||r.X+r.Width>1920||r.Y+r.Height>1080)throw new Exception("square property");}
            Assert(true,"square bounds property across desktop");
            foreach(double dpi in new[]{1.0,1.25,1.5,2.0})
            {
                var monitor=new Int32Rect(-2560,-200,2560,1440);var size=new Size(2560/dpi,1440/dpi);
                var desktop=new Point(-2100,375);var local=PixelCoordinates.ToLocal(desktop,monitor,size);var roundtrip=PixelCoordinates.ToDesktop(local,monitor,size);
                Assert(Math.Abs(roundtrip.X-desktop.X)<0.000001&&Math.Abs(roundtrip.Y-desktop.Y)<0.000001,$"DPI {dpi*100}% negative-origin transform roundtrip");
            }
            Assert(Selection.Between(-400,50,500,450,new(-1920,0,4480,1440),false)==new Int32Rect(-400,50,900,400),"cross-monitor physical pixel selection");
            var pixels=new byte[800*600*4];Array.Fill<byte>(pixels,255);
            var image=BitmapSource.Create(800,600,96,96,PixelFormats.Bgra32,null,pixels,800*4);image.Freeze();var d=new EditorDocument(image);
            d.Add(new Rect(100,100,200,100),Colors.Red,5);var id=d.State.Annotations[0].Id;
            d.Undo();Assert(d.State.Annotations.Length==0,"undo rectangle");d.Redo();Assert(d.State.Annotations.Length==1,"redo rectangle");
            d.Crop(new(50,50,400,300));Assert(d.State.Annotations[0].Bounds.X==100&&d.State.Crop.X==50,"crop preserves original coordinates");
            var output=ImageRenderer.Flatten(d);Assert(output.PixelWidth==400&&output.PixelHeight==300,"flatten crop dimensions");
            var copy=PixelCoordinates.CopyRegion(image,new(13,17,51,29));Assert(copy is not CroppedBitmap&&copy.PixelWidth==51&&copy.PixelHeight==29,"selected region independent of desktop bitmap");
            bool rejected=false;try{d.Crop(new(0,0,900,500));}catch(ArgumentOutOfRangeException){rejected=true;}Assert(rejected&&d.State.Crop.Width==400,"invalid crop rejected without mutation");
            var pixel=new byte[4];output.CopyPixels(new(50,70,1,1),pixel,4,0);Assert(pixel[2]==255&&pixel[1]==0&&pixel[0]==0,"annotation translated into crop pixels");
            foreach(double factor in new[]{0.25,0.5,0.75,1.0,1.25,1.5,2.0})
            {
                var view=new EditorCanvas(d){LayoutTransform=new ScaleTransform(factor,factor)};view.Refresh();view.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));view.Arrange(new Rect(view.DesiredSize));
                var after=ImageRenderer.Flatten(d);after.CopyPixels(new(50,70,1,1),pixel,4,0);
                Assert(after.PixelWidth==400&&after.PixelHeight==300&&pixel[2]==255&&pixel[1]==0,$"editor zoom {factor*100}% output position independent");
            }
            var clipping=new EditorDocument(image);clipping.Add(new(10,10,20,20),Colors.Blue,5);clipping.Crop(new(300,300,50,50));
            ImageRenderer.Flatten(clipping).CopyPixels(new(0,0,1,1),pixel,4,0);Assert(pixel[0]==255&&pixel[1]==255&&pixel[2]==255,"annotations outside crop clipped");
            d.Crop(new(10,10,100,100));Assert(d.State.Crop.X==60&&d.State.Crop.Y==60,"nested crop");d.Undo();
            d.Delete(id);Assert(d.State.Annotations.Length==0,"delete annotation");d.Undo();Assert(d.State.Annotations.Length==1,"undo deletion");
            d.Reset();Assert(d.State.Crop.Width==800&&d.State.Annotations.Length==0,"reset original");d.Undo();Assert(d.State.Crop.Width==400&&d.State.Annotations.Length==1,"undo reset");
            d.Undo();d.Add(new(10,10,10,10),Colors.Blue,2);Assert(!d.CanRedo,"new edit discards redo");
            for(int i=0;i<65;i++)d.Add(new(i,i,10,10),Colors.Red,1);int undos=0;while(d.CanUndo){d.Undo();undos++;}Assert(undos==50,"undo bounded to 50");Assert(ReferenceEquals(image,d.Original),"original bitmap shared across history");
            string temp=Path.Combine(Environment.CurrentDirectory,"BareCapture-test-"+Guid.NewGuid()+".png");
            try
            {
                Output.Save(output,temp);var loaded=Output.Load(temp);Assert(loaded.PixelWidth==400&&loaded.PixelHeight==300,"PNG roundtrip size");loaded.CopyPixels(new(50,70,1,1),pixel,4,0);Assert(pixel[2]==255&&pixel[1]==0,"PNG roundtrip annotation");
                bool collision=false;try{Output.Save(copy,temp);}catch(IOException){collision=true;}
                Assert(collision&&Output.Load(temp).PixelWidth==400,"save collision preserves existing file");
                Assert(Directory.GetFiles(Environment.CurrentDirectory,Path.GetFileName(temp)+".writing-*").Length==0,"save failure cleans temporary output");
            }
            finally{if(File.Exists(temp))File.Delete(temp);}
            var config=new AppSettings{GuideColor="invalid",RectangleColor="",HistoryLimit=999,StrokeWidth=99,Keys=null!,Modifiers=null!,SavePath="relative",OpenEditor=false};config.Normalize();
            Assert(config.HistoryLimit==20&&config.StrokeWidth==20&&config.GuideColor=="#FF0000"&&config.Keys.Length==3&&config.OpenEditor,"invalid settings normalize safely");
            var clone=config.Clone();clone.Keys[0]=0x42;Assert(config.Keys[0]!=clone.Keys[0],"settings cancel isolated from original arrays");
            string? previous=Environment.GetEnvironmentVariable("BARECAPTURE_DATA_DIR");string testRoot=Path.Combine(Environment.CurrentDirectory,".tools","test-runs","BareCapture-tests-"+Guid.NewGuid().ToString("N"));
            try
            {
                Environment.SetEnvironmentVariable("BARECAPTURE_DATA_DIR",testRoot);config.Save();var restored=AppSettings.Load();Assert(restored.StrokeWidth==20&&restored.HistoryLimit==20,"settings JSON roundtrip");
                var history=new CaptureHistory(10);for(int i=0;i<12;i++)history.Add(copy,10);
                Assert(history.Items.Count==10&&Directory.GetFiles(Path.Combine(testRoot,"history"),"*.png").Length==10,"history disk and thumbnail limit");
                var reopened=new CaptureHistory(10);Assert(reopened.Items.Count==10,"history restored from disk");
                reopened.Clear();Assert(Directory.GetFiles(Path.Combine(testRoot,"history")).Length==0,"history cleanup");
                File.WriteAllText(Path.Combine(testRoot,"settings.json"),"{broken");Assert(AppSettings.Load().HistoryLimit==20,"corrupt JSON recovers defaults");
            }
            finally
            {
                Environment.SetEnvironmentVariable("BARECAPTURE_DATA_DIR",previous);
                // Only the unique test-created directory is removed; never an application data directory.
                if(Directory.Exists(testRoot)&&Path.GetFileName(testRoot).StartsWith("BareCapture-tests-",StringComparison.Ordinal))Directory.Delete(testRoot,true);
            }
            report.AppendLine("Synthetic tests only: no screen capture, keyboard/mouse injection, changes to real startup entries or clipboard modification.");
            report.AppendLine($"{tests} checks passed.");File.WriteAllText("test-results.txt",report.ToString());return 0;
        }
        catch(Exception ex){report.AppendLine("FAIL "+ex);File.WriteAllText("test-results.txt",report.ToString());return 1;}
    }
}
