using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Windows.Media.Ocr;
using Windows.Globalization;
using Windows.Storage.Streams;
using Windows.Graphics.Imaging;
using BitmapDecoder = Windows.Graphics.Imaging.BitmapDecoder;
namespace NowLoot;

static class Desktop
{
    [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr hwnd, int id, uint mods, uint key);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr hwnd, int id);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hwnd, IntPtr insert, int x, int y, int w, int h, uint flags);
    public static Rectangle Area => Screen.FromPoint(Cursor.Position).WorkingArea;
    public static Point Position => Cursor.Position;
    public static Point Fit(Rectangle area, Point p, int w, int h) => new(Math.Clamp(p.X, area.Left, Math.Max(area.Left, area.Right - w)), Math.Clamp(p.Y, area.Top, Math.Max(area.Top, area.Bottom - h)));
    public static Bitmap Capture(int mode, out Point cursor)
    {
        var p = Position; var a = Screen.FromPoint(p).Bounds;
        int w = Math.Min(a.Width, mode == 4 ? 40 : mode == 5 ? 180 : 1120), h = Math.Min(a.Height, mode == 4 ? 40 : mode == 5 ? 180 : 800);
        var start = Fit(a, new(p.X - w / 2, p.Y - h / 2), w, h);
        cursor = new(p.X - start.X, p.Y - start.Y); var bitmap = new Bitmap(w, h);
        using var g = Graphics.FromImage(bitmap);
        g.CopyFromScreen(start, Point.Empty, bitmap.Size);
        return bitmap;
    }
    public static byte[] Fingerprint(Bitmap source)
    {
        using var small = new Bitmap(source, 10, 10);
        var bytes = new List<byte>();
        for (int i = 0; i < 10; i++) for (int j = 0; j < 10; j++)
        {
            var c = small.GetPixel(i, j); bytes.AddRange([c.R, c.G, c.B]);
        }
        return bytes.ToArray();
    }
    public static string? Match(byte[] sample, Dictionary<string, byte[]> icons)
    {
        var ranks = icons.Where(x => x.Value.Length == sample.Length).Select(x => (x.Key, Dist: x.Value.Zip(sample, (a, b) => Math.Abs(a - b)).Average())).OrderBy(x => x.Dist).ToArray();
        return ranks.Length > 0 && ranks[0].Dist < 16 && (ranks.Length == 1 || ranks[1].Dist - ranks[0].Dist > 5) ? ranks[0].Key : null;
    }
    public static Rectangle ScreenBounds => Screen.FromPoint(Position).Bounds;
    public static Bitmap CaptureMonitor(Rectangle area)
    {
        var frame = new Bitmap(area.Width, area.Height);
        using var g = Graphics.FromImage(frame);
        g.CopyFromScreen(area.Location, Point.Empty, area.Size);
        return frame;
    }
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hwnd, int index);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr hwnd, int index, int value);
    public static void PassThrough(IntPtr handle) => SetWindowLong(handle, -20, GetWindowLong(handle, -20) | 0x20 | 0x08000000 | 0x80);
    public record Line(string Text, Rectangle Box);
    public static async Task<string> Recognize(Bitmap bitmap, bool ru) => string.Join("\n", (await Lines(bitmap, ru)).Select(x => x.Text));
    public static async Task<Line[]> Lines(Bitmap bitmap, bool ru)
    {
        var engine = OcrEngine.TryCreateFromLanguage(new Language(ru ? "ru" : "en-US")) ?? throw new Exception("Windows OCR · " + (ru ? "ru" : "en-US"));
        using var ms = new MemoryStream();
        bitmap.Save(ms, ImageFormat.Png);
        using var stream = new InMemoryRandomAccessStream();
        using (var writer = new DataWriter(stream)) { writer.WriteBytes(ms.ToArray()); await writer.StoreAsync(); writer.DetachStream(); }
        stream.Seek(0);
        var decoder = await BitmapDecoder.CreateAsync(stream);
        using var input = await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore);
        return (await engine.RecognizeAsync(input)).Lines.Where(l => l.Words.Count > 0).Select(l =>
        {
            var boxes = l.Words.Select(w => w.BoundingRect).ToArray();
            return new Line(l.Text, Rectangle.FromLTRB((int)boxes.Min(b => b.Left), (int)boxes.Min(b => b.Top), (int)boxes.Max(b => b.Right), (int)boxes.Max(b => b.Bottom)));
        }).ToArray();
    }
}
