using System;
using System.Runtime.InteropServices;
using static M;

sealed partial class DesktopLife
{
    // Geometry only. Extended frame bounds exclude Windows' invisible resize border.
    [DllImport("dwmapi.dll")]
    static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out Native.RECT bounds, int size);

    bool allowPeek, allowGrip;
    float occlusion, brace, lean;
    double hold;
    IntPtr perch;
    Native.RECT previousEdge;
    Animator posed;
    Pose basePose;

    internal void Behaviour(bool peek, bool grip)
    {
        allowPeek = peek;
        allowGrip = grip;
    }

    // Apply after the sprite is rendered, before presenting the click-through layer.
    // Fade only pixels covered by the window. All coordinates here are physical.
    internal unsafe void Clip(Surface surface, int left, int top)
    {
        if (occlusion <= 0) return;
        var r = scene.window;
        int x0 = Math.Max(0,r.l-left), x1 = Math.Min(surface.w,r.r-left);
        int y0 = Math.Max(0,r.t-top), y1 = Math.Min(surface.h,r.b-top);
        if (x1 <= x0 || y1 <= y0) return;
        int keep = (int)Math.Round(256 * (1-occlusion));
        for (int y=y0; y<y1; y++)
        {
            byte* row = (byte*)surface.bits + 4*(y*surface.w+x0);
            for (int i=0; i<4*(x1-x0); i++) row[i] = (byte)((row[i]*keep+128)>>8);
        }
    }

    // These are render offsets only. Keep the animator's springs and paw targets clean.
    void ClearPose()
    {
        if (posed != null) posed.pose = basePose;
        posed = null;
        occlusion = 0;
    }

    void Decorate(Animator a, double dt, double scale, double k, bool perched, bool looking)
    {
        if (!perched || !allowGrip)
        {
            perch = IntPtr.Zero;
            brace = lean = 0;
            hold = 0;
        }
        else
        {
            if (perch == scene.active)
            {
                double dx = (scene.window.r-previousEdge.r)/(scale*k);
                double dy = (scene.window.t-previousEdge.t)/(scale*k);
                double slip = hypot(dx,dy);
                if (slip > 18 && slip < 400)
                {
                    hold = .28;
                    lean = (float)(-dx/slip);
                }
            }
            previousEdge = scene.window;
            perch = scene.active;
            hold -= dt;
            brace += ((hold>0 ? 1f : 0f)-brace)*(float)(1-Math.Exp(-(hold>0 ? 19 : 9)*dt));
        }
        if (!looking && brace < .001f) return;
        posed = a;
        basePose = a.pose;
        ref Pose p = ref a.pose;
        if (looking)
        {
            p.headRoll += .25f*occlusion;
            p.headYaw -= .18f*occlusion;
            p.headPitch += .1f*occlusion;
        }
        else
        {
            // Forepaws spread against the title bar, body lags the moving ledge.
            p.fl = V3.Mix(p.fl,new V3(18,15,5),brace);
            p.fr = V3.Mix(p.fr,new V3(18,-15,5),brace);
            p.chest += new V3(3,5*lean,-9)*brace;
            p.head += new V3(3,9*lean,-11)*brace;
            p.hip.z -= 5*brace;
            p.headRoll -= lean*.23f*brace;
            p.earBack = min(1,p.earBack+.65f*brace);
            p.tailSide -= .65f*lean*brace;
        }
    }
}
