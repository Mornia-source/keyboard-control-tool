using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

class IconGen
{
    static Bitmap DrawIcon(int size)
    {
        var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);

            float pad = size * 0.06f;
            var bgRect = new RectangleF(pad, pad, size - pad * 2, size - pad * 2);
            float bgRadius = size * 0.22f;

            using (var bgPath = RoundRect(bgRect, bgRadius))
            using (var bgBrush = new LinearGradientBrush(bgRect, Color.FromArgb(255, 0x2a, 0x63, 0xd9), Color.FromArgb(255, 0x1b, 0x40, 0x93), 60f))
            {
                g.FillPath(bgBrush, bgPath);
            }

            float kbPad = size * 0.20f;
            var kbRect = new RectangleF(kbPad, size * 0.32f, size - kbPad * 2, size * 0.40f);
            float kbRadius = size * 0.07f;
            using (var kbPath = RoundRect(kbRect, kbRadius))
            using (var kbBrush = new SolidBrush(Color.FromArgb(255, 0xec, 0xee, 0xf2)))
            using (var kbPen = new Pen(Color.FromArgb(120, 0x14, 0x2b, 0x66), Math.Max(1f, size * 0.01f)))
            {
                g.FillPath(kbBrush, kbPath);
                g.DrawPath(kbPen, kbPath);
            }

            int cols = 5, rows = 2;
            float gap = kbRect.Width * 0.035f;
            float keyW = (kbRect.Width - gap * (cols + 1)) / cols;
            float keyH = (kbRect.Height - gap * (rows + 1)) / rows;
            using (var keyBrush = new SolidBrush(Color.FromArgb(255, 0x4c, 0x8d, 0xff)))
            {
                for (int r = 0; r < rows; r++)
                {
                    for (int c = 0; c < cols; c++)
                    {
                        if (r == rows - 1 && c >= 1 && c <= 3) continue; // 留出空格键位置
                        float x = kbRect.X + gap + c * (keyW + gap);
                        float y = kbRect.Y + gap + r * (keyH + gap);
                        using (var keyPath = RoundRect(new RectangleF(x, y, keyW, keyH), keyW * 0.22f))
                            g.FillPath(keyBrush, keyPath);
                    }
                }
                float spaceW = keyW * 3 + gap * 2;
                float spaceX = kbRect.X + gap + 1 * (keyW + gap);
                float spaceY = kbRect.Y + gap + (rows - 1) * (keyH + gap);
                using (var spacePath = RoundRect(new RectangleF(spaceX, spaceY, spaceW, keyH), keyH * 0.3f))
                    g.FillPath(keyBrush, spacePath);
            }
        }
        return bmp;
    }

    static GraphicsPath RoundRect(RectangleF rect, float radius)
    {
        var path = new GraphicsPath();
        float d = radius * 2;
        path.AddArc(rect.X, rect.Y, d, d, 180, 90);
        path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
        path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
        path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    static byte[] PngBytes(Bitmap bmp)
    {
        using (var ms = new MemoryStream())
        {
            bmp.Save(ms, ImageFormat.Png);
            return ms.ToArray();
        }
    }

    static void Main(string[] args)
    {
        int[] sizes = { 16, 24, 32, 48, 64, 128, 256 };
        var pngs = new System.Collections.Generic.List<byte[]>();
        foreach (var s in sizes)
        {
            using (var bmp = DrawIcon(s))
                pngs.Add(PngBytes(bmp));
        }

        string outPath = args.Length > 0 ? args[0] : "app.ico";
        using (var fs = new FileStream(outPath, FileMode.Create, FileAccess.Write))
        using (var bw = new BinaryWriter(fs))
        {
            bw.Write((short)0);      // reserved
            bw.Write((short)1);      // type: icon
            bw.Write((short)sizes.Length);

            int offset = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++)
            {
                int s = sizes[i];
                bw.Write((byte)(s >= 256 ? 0 : s));
                bw.Write((byte)(s >= 256 ? 0 : s));
                bw.Write((byte)0);   // color palette
                bw.Write((byte)0);   // reserved
                bw.Write((short)1);  // color planes
                bw.Write((short)32); // bits per pixel
                bw.Write(pngs[i].Length);
                bw.Write(offset);
                offset += pngs[i].Length;
            }
            foreach (var data in pngs) bw.Write(data);
        }
        Console.WriteLine("Icon written: " + outPath);
    }
}
