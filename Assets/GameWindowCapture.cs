#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
using System;
using System.Runtime.InteropServices;

internal static class GameWindowCapture
{
    public sealed class Frame
    {
        public int Width;
        public int Height;
        public byte[] Rgb;
    }

    public static Frame Capture(IntPtr window)
    {
        if (!ChatGameActivity.IsForeground(window) || !GetClientRect(window, out Rect client))
            return null;
        int width = client.Right - client.Left;
        int height = client.Bottom - client.Top;
        if (width < 1 || height < 1 || width > 8192 || height > 8192)
            return null;

        double scale = Math.Min(1, 800d / Math.Max(width, height));
        int outputWidth = Math.Max(1, (int)(width * scale));
        int outputHeight = Math.Max(1, (int)(height * scale));
        IntPtr screen = GetDC(IntPtr.Zero);
        if (screen == IntPtr.Zero)
            return null;

        IntPtr source = IntPtr.Zero, output = IntPtr.Zero, sourceBitmap = IntPtr.Zero, outputBitmap = IntPtr.Zero;
        IntPtr oldSource = IntPtr.Zero, oldOutput = IntPtr.Zero;
        try
        {
            source = CreateCompatibleDC(screen);
            output = CreateCompatibleDC(screen);
            sourceBitmap = CreateCompatibleBitmap(screen, width, height);
            var info = new BitmapInfo
            {
                Size = (uint)Marshal.SizeOf<BitmapInfo>(),
                Width = outputWidth,
                Height = outputHeight,
                Planes = 1,
                BitCount = 32
            };
            outputBitmap = CreateDIBSection(screen, ref info, 0, out IntPtr pixels, IntPtr.Zero, 0);
            if (source == IntPtr.Zero || output == IntPtr.Zero || sourceBitmap == IntPtr.Zero || outputBitmap == IntPtr.Zero)
                return null;

            oldSource = SelectObject(source, sourceBitmap);
            oldOutput = SelectObject(output, outputBitmap);
            if (oldSource == IntPtr.Zero || oldOutput == IntPtr.Zero)
                return null;

            const uint clientOnlyWithFullContent = 3;
            if (!PrintWindow(window, source, clientOnlyWithFullContent) || !ChatGameActivity.IsForeground(window)
                || !StretchBlt(output, 0, 0, outputWidth, outputHeight, source, 0, 0, width, height, 0x00CC0020))
                return null;

            GdiFlush();
            int pixelCount = outputWidth * outputHeight;
            var bgra = new byte[pixelCount * 4];
            Marshal.Copy(pixels, bgra, 0, bgra.Length);
            var rgb = new byte[pixelCount * 3];
            bool varies = false;
            for (int i = 0, j = 0; i < bgra.Length; i += 4, j += 3)
            {
                rgb[j] = bgra[i + 2];
                rgb[j + 1] = bgra[i + 1];
                rgb[j + 2] = bgra[i];
                varies |= rgb[j] != rgb[0] || rgb[j + 1] != rgb[1] || rgb[j + 2] != rgb[2];
            }
            return varies ? new Frame { Width = outputWidth, Height = outputHeight, Rgb = rgb } : null;
        }
        finally
        {
            if (oldSource != IntPtr.Zero) SelectObject(source, oldSource);
            if (oldOutput != IntPtr.Zero) SelectObject(output, oldOutput);
            if (sourceBitmap != IntPtr.Zero) DeleteObject(sourceBitmap);
            if (outputBitmap != IntPtr.Zero) DeleteObject(outputBitmap);
            if (source != IntPtr.Zero) DeleteDC(source);
            if (output != IntPtr.Zero) DeleteDC(output);
            ReleaseDC(IntPtr.Zero, screen);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfo
    {
        public uint Size;
        public int Width, Height;
        public ushort Planes, BitCount;
        public uint Compression, SizeImage;
        public int XPelsPerMeter, YPelsPerMeter;
        public uint ColorsUsed, ColorsImportant;
    }

    [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr window, out Rect rect);
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr window);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr window, IntPtr dc);
    [DllImport("user32.dll")] private static extern bool PrintWindow(IntPtr window, IntPtr dc, uint flags);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleBitmap(IntPtr dc, int width, int height);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateDIBSection(IntPtr dc, ref BitmapInfo info,
        uint usage, out IntPtr bits, IntPtr section, uint offset);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr dc, IntPtr handle);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr handle);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] private static extern bool GdiFlush();
    [DllImport("gdi32.dll")] private static extern bool StretchBlt(IntPtr dest, int x, int y, int width, int height,
        IntPtr source, int sourceX, int sourceY, int sourceWidth, int sourceHeight, uint operation);
}
#endif
