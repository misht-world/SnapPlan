using System.Runtime.InteropServices;
using SnapPlan.Core.Model;

namespace SnapPlan.App.Infrastructure;

/// <summary>The standard Windows colour dialog (comdlg32), for the "custom colour" of SPEC §4. No extra packages.</summary>
internal static class ColorPicker
{
    private const int CC_RGBINIT = 0x1;
    private const int CC_FULLOPEN = 0x2;

    // The dialog's 16 "custom colours" slots, kept for the app session.
    private static readonly int[] CustomColors = new int[16];

    [StructLayout(LayoutKind.Sequential)]
    private struct CHOOSECOLOR
    {
        public int lStructSize;
        public IntPtr hwndOwner;
        public IntPtr hInstance;
        public int rgbResult;
        public IntPtr lpCustColors;
        public int Flags;
        public IntPtr lCustData;
        public IntPtr lpfnHook;
        public IntPtr lpTemplateName;
    }

    [DllImport("comdlg32.dll", EntryPoint = "ChooseColorW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ChooseColor(ref CHOOSECOLOR cc);

    /// <summary>Shows the dialog; null when cancelled.</summary>
    public static Color32? Pick(IntPtr owner, Color32 initial)
    {
        var handle = GCHandle.Alloc(CustomColors, GCHandleType.Pinned);
        try
        {
            var cc = new CHOOSECOLOR
            {
                lStructSize = Marshal.SizeOf<CHOOSECOLOR>(),
                hwndOwner = owner,
                rgbResult = initial.R | (initial.G << 8) | (initial.B << 16), // COLORREF 0x00BBGGRR
                lpCustColors = handle.AddrOfPinnedObject(),
                Flags = CC_RGBINIT | CC_FULLOPEN,
            };
            if (!ChooseColor(ref cc))
                return null;
            int c = cc.rgbResult;
            return Color32.FromRgb((byte)(c & 0xFF), (byte)((c >> 8) & 0xFF), (byte)((c >> 16) & 0xFF));
        }
        finally
        {
            handle.Free();
        }
    }
}
