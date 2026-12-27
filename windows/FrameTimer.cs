using System;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

// A single one-shot timer per overlay. Sleeping for rounded millisecond intervals
// on a background thread can alternate between short and long frames.
sealed class FrameTimer : IDisposable
{
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern SafeWaitHandle CreateWaitableTimerExW(IntPtr attributes,string name,uint flags,uint access);
    [DllImport("kernel32.dll")]
    static extern bool SetWaitableTimer(SafeWaitHandle timer,ref long time,int period,IntPtr callback,IntPtr arg,bool resume);
    [DllImport("kernel32.dll")]
    static extern uint WaitForSingleObject(SafeWaitHandle timer,uint timeout);
    readonly SafeWaitHandle handle=CreateWaitableTimerExW(IntPtr.Zero,null,2,0x100002);
    public void Wait(double seconds)
    {
        if(seconds<=0) return;
        long ticks=-Math.Max(1L,(long)(seconds*10000000));
        if(!handle.IsInvalid && SetWaitableTimer(handle,ref ticks,0,IntPtr.Zero,IntPtr.Zero,false))
        {
            WaitForSingleObject(handle,(uint)Math.Ceiling(seconds*1000)+5);
            return;
        }
        int ms=(int)Math.Round(seconds*1000);
        if(ms>0) Thread.Sleep(ms);
    }
    public void Dispose()=>handle.Dispose();
}
