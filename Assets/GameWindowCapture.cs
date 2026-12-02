using System;
#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
using System.Runtime.InteropServices;
#endif

internal readonly struct FrameDiff
{
    public static readonly FrameDiff FullChange = new FrameDiff(1f, 1f);

    public float MeanDiff { get; }
    public float ChangedBlockRatio { get; }

    public FrameDiff(float meanDiff, float changedBlockRatio)
    {
        MeanDiff = meanDiff;
        ChangedBlockRatio = changedBlockRatio;
    }
}

internal static class GameWindowCapture
{
    public const int DefaultMaxDimension = 512;
    public const int ThumbnailWidth = 32;
    public const int ThumbnailHeight = 18;
    public const int ThumbnailLength = ThumbnailWidth * ThumbnailHeight;

    private const int BlockChangeLumaThreshold = 14;

    public static FrameDiff CompareThumbnails(byte[] previous, byte[] current)
    {
        if (previous == null || current == null || previous.Length != current.Length || previous.Length == 0)
            return FrameDiff.FullChange;

        long sumDiff = 0;
        int changedBlocks = 0;
        int length = previous.Length;
        for (int i = 0; i < length; i++)
        {
            int diff = Math.Abs(current[i] - previous[i]);
            sumDiff += diff;
            if (diff >= BlockChangeLumaThreshold)
                changedBlocks++;
        }

        return new FrameDiff(sumDiff / (length * 255f), changedBlocks / (float)length);
    }

#if UNITY_EDITOR_WIN || (UNITY_STANDALONE_WIN && !UNITY_EDITOR)
    public sealed class Frame
    {
        public int Width;
        public int Height;
        public byte[] Rgb;
        public byte[] Thumbnail;
    }

    public static Frame Capture(IntPtr window, int maxDimension = DefaultMaxDimension)
    {
        if (IsIconic(window) || !ChatGameActivity.IsForeground(window) || !GetClientRect(window, out Rect client))
            return null;
        int width = client.Right - client.Left;
        int height = client.Bottom - client.Top;
        if (width < 1 || height < 1 || width > 8192 || height > 8192)
            return null;

        int clampedMax = Math.Clamp(maxDimension, 128, 1024);
        double scale = Math.Min(1d, (double)clampedMax / Math.Max(width, height));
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
            var thumbSum = new int[ThumbnailLength];
            var thumbCount = new int[ThumbnailLength];
            bool varies = false;
            byte firstR = bgra[2];
            byte firstG = bgra[1];
            byte firstB = bgra[0];
            int bgraOffset = 0;
            int rgbOffset = 0;
            for (int y = 0; y < outputHeight; y++)
            {
                int ty = (y * ThumbnailHeight) / outputHeight;
                int rowOffset = ty * ThumbnailWidth;
                for (int x = 0; x < outputWidth; x++)
                {
                    byte b = bgra[bgraOffset];
                    byte g = bgra[bgraOffset + 1];
                    byte r = bgra[bgraOffset + 2];
                    bgraOffset += 4;

                    rgb[rgbOffset] = r;
                    rgb[rgbOffset + 1] = g;
                    rgb[rgbOffset + 2] = b;
                    rgbOffset += 3;

                    varies |= r != firstR || g != firstG || b != firstB;

                    int cell = rowOffset + (x * ThumbnailWidth) / outputWidth;
                    thumbSum[cell] += (77 * r + 150 * g + 29 * b) >> 8;
                    thumbCount[cell]++;
                }
            }

            if (!varies)
                return null;

            var thumbnail = new byte[ThumbnailLength];
            for (int k = 0; k < ThumbnailLength; k++)
            {
                int count = thumbCount[k];
                if (count > 0)
                {
                    thumbnail[k] = (byte)(thumbSum[k] / count);
                }
                else
                {
                    int sx = ((k % ThumbnailWidth) * outputWidth) / ThumbnailWidth;
                    int sy = ((k / ThumbnailWidth) * outputHeight) / ThumbnailHeight;
                    int idx = (sy * outputWidth + sx) * 3;
                    thumbnail[k] = (byte)((77 * rgb[idx] + 150 * rgb[idx + 1] + 29 * rgb[idx + 2]) >> 8);
                }
            }

            return new Frame
            {
                Width = outputWidth,
                Height = outputHeight,
                Rgb = rgb,
                Thumbnail = thumbnail
            };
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

    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr window);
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
#endif
}
