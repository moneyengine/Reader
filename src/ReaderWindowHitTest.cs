using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;

namespace LightReader;

public partial class NativeReaderWindow
{
    [StructLayout(LayoutKind.Sequential)] struct HitTestRect { public int Left,Top,Right,Bottom; }
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd,out HitTestRect rect);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int width,int height,uint flags);
    void InstallReaderHitTest()
    {
        HwndSource? source=null;
        IntPtr HitTest(IntPtr hwnd,int message,IntPtr wParam,IntPtr lParam,ref bool handled)
        {
            if(message==0x83){handled=true;return IntPtr.Zero;} // Keep the custom frame entirely client-rendered.
            if(message!=0x84||!GetWindowRect(hwnd,out var rect))return IntPtr.Zero;
            // Native hit tests must not query FlowDocument's formatter during layout.
            handled=true;
            var packed=lParam.ToInt64();var x=(short)(packed&0xffff);var y=(short)((packed>>16)&0xffff);
            var dpi=VisualTreeHelper.GetDpi(this);
            var point=PointFromScreen(new Point(x,y));
            if(WindowState!=WindowState.Maximized){
                var borderX=7*dpi.DpiScaleX;var borderY=7*dpi.DpiScaleY;
                var clientWidth=WindowFrame.Width+WindowFrame.Margin.Left+WindowFrame.Margin.Right;
                var clientHeight=WindowFrame.Height+WindowFrame.Margin.Top+WindowFrame.Margin.Bottom;
                bool left=x<rect.Left+borderX||point.X<7,right=x>=rect.Right-borderX||point.X>=clientWidth-7,
                    top=y<rect.Top+borderY||point.Y<7,bottom=y>=rect.Bottom-borderY||point.Y>=clientHeight-7;
                if(top)return new IntPtr(left?13:right?14:12);
                if(bottom)return new IntPtr(left?16:right?17:15);
                if(left)return new IntPtr(10);
                if(right)return new IntPtr(11);
            }
            var title=(DockPanel)((Grid)WindowFrame.Child).Children[0];
            var origin=title.TransformToAncestor(this).Transform(new Point());
            if(point.Y<origin.Y||point.Y>=origin.Y+title.ActualHeight)return new IntPtr(1);
            foreach(var child in title.Children.OfType<FrameworkElement>().Where(e=>e.IsVisible)){
                var at=child.TransformToAncestor(this).Transform(new Point());
                if(point.X>=at.X&&point.X<at.X+child.ActualWidth&&point.Y>=at.Y&&point.Y<at.Y+child.ActualHeight)return new IntPtr(1);
            }
            return new IntPtr(2);
        }
        SourceInitialized+=(_,_)=>{
            WindowChrome.SetWindowChrome(this,null);
            source=HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
            source?.AddHook(HitTest);
            SetWindowPos(new WindowInteropHelper(this).Handle,IntPtr.Zero,0,0,0,0,0x37);
        };
        Closed+=(_,_)=>source?.RemoveHook(HitTest);
    }
}
