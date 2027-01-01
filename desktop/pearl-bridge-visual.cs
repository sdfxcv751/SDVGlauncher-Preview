using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
static class Program {
  delegate bool EnumProc(IntPtr hwnd,IntPtr data);
  [StructLayout(LayoutKind.Sequential)] struct Rect { public int Left,Top,Right,Bottom; }
  [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb,IntPtr data);
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr hwnd,StringBuilder title,int capacity);
  [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd,out Rect rect);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
  [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr hwnd,int action);
  [STAThread] static int Main(string[] args) {
    int pid;
    if(args.Length<1 || args.Length>2 || !Int32.TryParse(args[0],out pid)||pid<1)return 2;
    bool check=args.Length==2&&args[1]=="--check-hidden";
    if(args.Length==2&&!check)return 2;
    try {
      using(Process process=Process.GetProcessById(pid)){
        var wanted=Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"backend","SDVGLauncher.exe"));
        if(!String.Equals(wanted,process.MainModule.FileName,StringComparison.OrdinalIgnoreCase))return 3;
        for(int i=0;i<60&&!process.HasExited;i++){
          int count=0; IntPtr found=IntPtr.Zero;
          EnumWindows(delegate(IntPtr h,IntPtr unused){
            uint p; GetWindowThreadProcessId(h,out p);
            if(p!=(uint)pid)return true;
            StringBuilder title=new StringBuilder(32);
            if(GetWindowText(h,title,title.Capacity)!=4||title.ToString()!="SDVG")return true;
            Rect r;
            if(!GetWindowRect(h,out r))return true;
            int w=r.Right-r.Left, ht=r.Bottom-r.Top;
            if(w<=0||w>=260||ht<=0||ht>=110)return true;
            found=h;count++;return true;
          },IntPtr.Zero);
          if(count>1)return 4;
          if(count==1){
            if(!IsWindowVisible(found)){
              if(check){return 0;}
            } else if(check)return 8;
            else{
              if(!ShowWindowAsync(found,0))return 5;
              Thread.Sleep(150);
              return !IsWindowVisible(found)&&!process.HasExited?0:6;
            }
          }
          if(check&&i>=5)return 7;
          Thread.Sleep(100);
        }
      }
      return 7;
    } catch {return 9;}
  }
}