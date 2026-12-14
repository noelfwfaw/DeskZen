using System;
using System.Drawing;
using System.Runtime.InteropServices;

namespace DeskZen.Core
{
    /// <summary>轻量毛玻璃（亚克力模糊）效果，由 DWM 合成，几乎不占 CPU。</summary>
    internal static class Glass
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct AccentPolicy
        {
            public int AccentState;
            public int AccentFlags;
            public int GradientColor;
            public int AnimationId;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WindowCompositionAttributeData
        {
            public int Attribute;
            public IntPtr Data;
            public int SizeOfData;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern int SetWindowCompositionAttribute(IntPtr hwnd, ref WindowCompositionAttributeData data);

        public static bool Apply(IntPtr handle, bool enabled, Color tint)
        {
            if (handle == IntPtr.Zero)
            {
                return false;
            }
            if (ApplyState(handle, enabled ? 4 : 0, tint))
            {
                return true;
            }
            // 部分系统只支持经典模糊
            return enabled && ApplyState(handle, 3, tint);
        }

        private static bool ApplyState(IntPtr handle, int state, Color tint)
        {
            try
            {
                AccentPolicy policy = new AccentPolicy();
                policy.AccentState = state;
                policy.AccentFlags = 2;
                int alpha = state == 0 ? 0 : 140;
                policy.GradientColor = (alpha << 24) | (tint.B << 16) | (tint.G << 8) | tint.R;
                int size = Marshal.SizeOf(typeof(AccentPolicy));
                IntPtr memory = Marshal.AllocHGlobal(size);
                try
                {
                    Marshal.StructureToPtr(policy, memory, false);
                    WindowCompositionAttributeData data = new WindowCompositionAttributeData();
                    data.Attribute = 19; // WCA_ACCENT_POLICY
                    data.Data = memory;
                    data.SizeOfData = size;
                    return SetWindowCompositionAttribute(handle, ref data) != 0;
                }
                finally
                {
                    Marshal.FreeHGlobal(memory);
                }
            }
            catch
            {
                return false;
            }
        }
    }
}
