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
    public static Bitmap Capture(bool icon)
    {
        var p = Position; var a = Screen.FromPoint(p).Bounds;
        int w = Math.Min(a.Width, icon ? 40 : 1120), h = Math.Min(a.Height, icon ? 40 : 800);
        var start = Fit(a, new(p.X - w / 2, p.Y - h / 2), w, h);
        var bitmap = new Bitmap(w, h);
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
    public static async Task<string> Recognize(Bitmap bitmap, bool ru)
    {
        var engine = OcrEngine.TryCreateFromLanguage(new Language(ru ? "ru" : "en-US")) ?? throw new Exception("Windows OCR · " + (ru ? "ru" : "en-US"));
        using var ms = new MemoryStream();
        bitmap.Save(ms, ImageFormat.Png);
        using var stream = new InMemoryRandomAccessStream();
        using (var writer = new DataWriter(stream)) { writer.WriteBytes(ms.ToArray()); await writer.StoreAsync(); writer.DetachStream(); }
        stream.Seek(0);
        var decoder = await BitmapDecoder.CreateAsync(stream);
        using var input = await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore);
        return string.Join("\n", (await engine.RecognizeAsync(input)).Lines.Select(l => l.Text));
    }
}
