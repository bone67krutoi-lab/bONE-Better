using System;
using System.Runtime.InteropServices;
namespace IamgriBetter.History;
internal static class AccentPicker
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Dialog {
        internal int Size;
        internal IntPtr Owner,Instance;
        internal uint Color;
        internal IntPtr Custom;
        internal uint Flags;
        internal IntPtr Data,Hook,Template;
    }
    [DllImport("comdlg32.dll", CharSet=CharSet.Unicode)]
    private static extern bool ChooseColorW(ref Dialog dialog);
    [DllImport("user32.dll")] private static extern IntPtr GetActiveWindow();
    internal static string Select(string current) {
        uint.TryParse((current??"").TrimStart('#'),System.Globalization.NumberStyles.HexNumber,null,out var rgb);
        var buffer=Marshal.AllocHGlobal(64);
        try {
            for(int i=0;i<16;i++)Marshal.WriteInt32(buffer,i*4,0xffffff);
            var dialog=new Dialog {Size=Marshal.SizeOf<Dialog>(),Owner=GetActiveWindow(),Custom=buffer,
                Flags=3,Color=((rgb&255)<<16)|(rgb&0xff00)|(rgb>>16)};
            if(!ChooseColorW(ref dialog))return null;
            rgb=((dialog.Color&255)<<16)|(dialog.Color&0xff00)|(dialog.Color>>16);
            return "#"+rgb.ToString("X6");
        } finally {Marshal.FreeHGlobal(buffer);}
    }
}
