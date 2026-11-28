using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using LightReader;

static class SmallWindowChecks
{
    [DllImport("user32.dll",SetLastError=true)] static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int width,int height,uint flags);
    [StructLayout(LayoutKind.Sequential)] struct ClientRect {public int Left,Top,Right,Bottom;}
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr hwnd,out ClientRect rect);
    public static async Task Run()
    {
        var done=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var profile=Path.Combine(Path.GetTempPath(),"LightReaderSmallWindowTests",Guid.NewGuid().ToString("N"),"state.dat");
        new ReaderState{Text=""}.Save(profile);
        var thread=new Thread(()=>{
            var app=new Application();var window=new NativeReaderWindow(profile);
            window.Loaded+=async (_,_)=>{
                await Task.Yield();
                try{
                    T Find<T>(string name) where T:class=>(T)window.FindName(name);
                    void Call(string name)=>window.GetType().GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(window,new object[]{window,new RoutedEventArgs()});
                    void CheckFooter(){
                        window.UpdateLayout();
                        if(!GetClientRect(new WindowInteropHelper(window).Handle,out var rect))throw new Exception("Cannot inspect native client size");
                        var source=HwndSource.FromHwnd(new WindowInteropHelper(window).Handle)!;
                        var client=source.CompositionTarget.TransformFromDevice.Transform(new Point(rect.Right,rect.Bottom));
                        foreach(var name in new[]{"PlayerDock","PlayButton","StopButton","Seek","Voice","PositionLabel","PlayerState"}){
                            var element=Find<FrameworkElement>(name);var point=element.TransformToAncestor(window).Transform(new Point());
                            if(!element.IsVisible||element.ActualHeight<=0||point.Y<0||point.Y+element.ActualHeight>client.Y+1||point.X<0||point.X+element.ActualWidth>client.X+1)
                                throw new Exception($"{name} clipped at native client {client.X:0}x{client.Y:0}: top={point.Y:0}, height={element.ActualHeight:0}");
                        }
                        var footer=Find<Border>("PlayerDock");var top=footer.TransformToAncestor(window).Transform(new Point()).Y;
                        if(Math.Abs(top+footer.ActualHeight+Find<Border>("WindowFrame").Margin.Bottom-client.Y)>3)throw new Exception("Playback footer is not anchored to the native client bottom");
                        var footerGrid=(Grid)footer.Child;
                        foreach(var element in Descendants(footerGrid).OfType<FrameworkElement>().Where(e=>e.IsVisible&&e is Button or ComboBox)){
                            var point=element.TransformToAncestor(window).Transform(new Point());
                            if(point.Y+element.ActualHeight>client.Y+1||point.X+element.ActualWidth>client.X+1)throw new Exception("Footer command clipped: "+element.ToolTip);
                        }
                    }
                    IEnumerable<DependencyObject> Descendants(DependencyObject root){for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){var child=VisualTreeHelper.GetChild(root,i);yield return child;foreach(var nested in Descendants(child))yield return nested;}}
                    async Task Resize(int width,int height){
                        var dpi=VisualTreeHelper.GetDpi(window);
                        if(!SetWindowPos(new WindowInteropHelper(window).Handle,IntPtr.Zero,0,0,(int)(width*dpi.DpiScaleX),(int)(height*dpi.DpiScaleY),0x16))throw new System.ComponentModel.Win32Exception();
                        await Task.Delay(100);
                        if(!GetClientRect(new WindowInteropHelper(window).Handle,out var rect)||Math.Abs(rect.Bottom/dpi.DpiScaleY-height)>2)throw new Exception("Native resize did not reach requested client height");
                        CheckFooter();
                        var small=height<600;
                        foreach(var name in new[]{"Header","CaptureButton","ImageOcrButton","TextCount","ReadNavButton"})
                            if(Find<FrameworkElement>(name).IsVisible==small)throw new Exception($"{name} adaptive visibility wrong at height {height}");
                        if(small&&Find<RichTextBox>("ReadingView").ActualHeight<height-180)throw new Exception("Hidden chrome did not release reading height");
                    }
                    foreach(var size in new[]{(820,287),(820,240),(952,386),(820,320),(1180,360),(952,599),(952,600),(820,600),(1180,800)})await Resize(size.Item1,size.Item2);
                    Find<TextBox>("Editor").Text=string.Join("\n\n",Enumerable.Repeat("窗口缩小时正文应该滚动，底部播放栏始终可见。",60));Call("PreviewReading");
                    await Resize(952,386);Call("PreviewOcrImage");await Resize(820,287);Call("CloseOriginal");
                    GetClientRect(new WindowInteropHelper(window).Handle,out var captureRect);var captureDpi=VisualTreeHelper.GetDpi(window);
                    var bitmap=new RenderTargetBitmap(captureRect.Right,captureRect.Bottom,captureDpi.PixelsPerInchX,captureDpi.PixelsPerInchY,PixelFormats.Pbgra32);bitmap.Render(window);
                    var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));Directory.CreateDirectory("artifacts");using(var file=File.Create("artifacts/small-window-footer.png"))png.Save(file);
                    Call("Compact");await Task.Delay(80);
                    if(Find<Border>("PlayerDock").TransformToAncestor(window).Transform(new Point()).Y+Find<Border>("PlayerDock").ActualHeight>window.ActualHeight+1)throw new Exception("Compact footer clipped");
                    Call("Compact");await Task.Delay(80);CheckFooter();
                    if(Find<DockPanel>("Header").IsVisible||Find<TextBlock>("TextCount").IsVisible)throw new Exception("Compact restore lost minimal reading layout");
                    await Resize(1180,800);Call("PreviewOcrImage");await Task.Delay(40);
                    if(!Find<Border>("OriginalPanel").IsVisible)throw new Exception("Inspector not restored at larger size");
                    window.WindowState=WindowState.Maximized;await Task.Delay(100);CheckFooter();window.WindowState=WindowState.Normal;await Task.Delay(100);CheckFooter();
                    Console.WriteLine($"PASS native client bounds down to 820x240 and 820x287 at {captureDpi.DpiScaleY:P0} DPI, all footer commands/progress, adaptive chrome, maximize and compact restore");
                    done.TrySetResult();
                }catch(Exception ex){done.TrySetException(ex);}
                finally{window.Close();}
            };app.Run(window);
        });
        thread.SetApartmentState(ApartmentState.STA);thread.Start();await done.Task.WaitAsync(TimeSpan.FromSeconds(30));if(!thread.Join(3000))throw new Exception("Small-window STA did not exit");
    }
}
