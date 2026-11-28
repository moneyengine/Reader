using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace LightReader;

public partial class NativeReaderWindow
{
    [StructLayout(LayoutKind.Sequential)] struct ClientRect { public int Left,Top,Right,Bottom; }
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr window,out ClientRect rect);
    bool viewportUpdateQueued;
    void TrackReaderViewport()
    {
        HwndSource? source=null;
        void QueueUpdate(){
            if(viewportUpdateQueued)return;
            viewportUpdateQueued=true;
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded,(Action)(()=>{viewportUpdateQueued=false;FitReaderViewport();}));
        }
        IntPtr Hook(IntPtr hwnd,int message,IntPtr wParam,IntPtr lParam,ref bool handled){
            if(message is 0x5 or 0x47 or 0x2E0)QueueUpdate(); // Size, window-position and DPI changes.
            return IntPtr.Zero;
        }
        SourceInitialized+=(_,_)=>{source=HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);source?.AddHook(Hook);QueueUpdate();};
        SizeChanged+=(_,_)=>QueueUpdate();
        StateChanged+=(_,_)=>QueueUpdate();
        Closed+=(_,_)=>source?.RemoveHook(Hook);
        WindowFrame.HorizontalAlignment=HorizontalAlignment.Left;
        WindowFrame.VerticalAlignment=VerticalAlignment.Top;
    }
    void FitReaderViewport()
    {
        var hwnd=new WindowInteropHelper(this).Handle;
        if(hwnd==IntPtr.Zero||WindowState==WindowState.Minimized||!GetClientRect(hwnd,out var rect)||rect.Right<=0||rect.Bottom<=0)return;
        var source=HwndSource.FromHwnd(hwnd);
        if(source?.CompositionTarget is not {} target)return;
        var size=target.TransformFromDevice.Transform(new Point(rect.Right,rect.Bottom));
        // WPF can arrange Window at MinHeight even when the native client is smaller.
        // Bound the root to the visible client so its footer is never placed below it.
        WindowFrame.Width=Math.Max(0,size.X-WindowFrame.Margin.Left-WindowFrame.Margin.Right);
        WindowFrame.Height=Math.Max(0,size.Y-WindowFrame.Margin.Top-WindowFrame.Margin.Bottom);
        LayoutStitchFooter();AdaptPanels();
    }
}
