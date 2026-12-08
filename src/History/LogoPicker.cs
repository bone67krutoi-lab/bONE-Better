using System;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace IamgriBetter.History;

internal static class LogoPicker
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct OpenFileName
    {
        internal int Size;
        internal IntPtr Owner, Instance;
        internal string Filter;
        internal IntPtr CustomFilter;
        internal int MaxCustomFilter, FilterIndex;
        internal IntPtr File;
        internal int MaxFile;
        internal IntPtr FileTitle;
        internal int MaxFileTitle;
        internal string InitialDirectory, Title;
        internal uint Flags;
        internal ushort FileOffset, ExtensionOffset;
        internal string DefaultExtension;
        internal IntPtr CustomData, Hook, Template, Reserved;
        internal int ReservedCount, FlagsEx;
    }

    [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern bool GetOpenFileNameW(ref OpenFileName dialog);

    [DllImport("comdlg32.dll")]
    private static extern int CommDlgExtendedError();

    [DllImport("user32.dll")]
    private static extern IntPtr GetActiveWindow();

    internal static string Select(string title = null)
    {
        title ??= ModLocale.Pick("Выбери логотип клуба", "Select club logo");
        const int capacity = 32768;
        var buffer = Marshal.AllocHGlobal(capacity * sizeof(char));
        try
        {
            Marshal.WriteInt16(buffer, 0);
            var dialog = new OpenFileName {
                Size = Marshal.SizeOf<OpenFileName>(),
                Owner = GetActiveWindow(),
                File = buffer,
                MaxFile = capacity,
                Filter = ModLocale.Pick("Изображения PNG (*.png)\0*.png\0\0", "PNG images (*.png)\0*.png\0\0"),
                FilterIndex = 1,
                Title = title,
                DefaultExtension = "png",
                Flags = 0x00080000 | 0x00001000 | 0x00000800 | 0x00000008
            };
            if (GetOpenFileNameW(ref dialog))
                return Marshal.PtrToStringUni(buffer);
            int error = CommDlgExtendedError();
            if (error != 0)
                throw new InvalidOperationException(ModLocale.Pick($"Ошибка диалога Windows 0x{error:X}", $"Windows dialog error 0x{error:X}"));
            return null;
        }
        finally { Marshal.FreeHGlobal(buffer); }
    }
}
