using System.Diagnostics;
using System.Security.Cryptography;
using System.Net.Http;
using System.Windows;
namespace NowLoot;

partial class Panel
{
    bool checking;
    async Task Updates(bool manual)
    {
        if (checking) return;
        checking = true;
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(3), MaxResponseContentBufferSize = 180000000 };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("NowLoot/0.2.5");
            using var res = await http.GetAsync("https://api.github.com/repos/YaPlay/NowLoot/releases/latest");
            if ((int)res.StatusCode == 404) { if (manual) Popup(L("Пока нет релизов", "No releases yet")); return; }
            res.EnsureSuccessStatusCode();
            var json = JsonSerializer.Deserialize<JsonElement>(await res.Content.ReadAsStringAsync());
            var tag = json.GetProperty("tag_name").GetString()!;
            if (!Regex.IsMatch(tag, @"^v\d+\.\d+\.\d+$")) throw new InvalidDataException(tag);
            if (Version.Parse(tag[1..]) <= typeof(Panel).Assembly.GetName().Version!) { if (manual) Popup(L("Установлена актуальная версия", "Up to date")); return; }
            update = tag + L(" · Настройки", " · Settings");
            if (!manual) { Draw(); return; }
            var asset = json.GetProperty("assets").EnumerateArray().Single(x => x.GetProperty("name").GetString() == "NowLoot-Setup.exe");
            var sha = asset.GetProperty("digest").GetString()!;
            if (!Regex.IsMatch(sha ?? "", "^sha256:[a-fA-F0-9]{64}$")) throw new InvalidDataException("SHA-256");
            if (MessageBox.Show(this, L("Скачать установщик ", "Download installer ") + tag + "?", "NowLoot", MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
            var data = await http.GetByteArrayAsync($"https://github.com/YaPlay/NowLoot/releases/download/{tag}/NowLoot-Setup.exe");
            if (!string.Equals("sha256:" + Convert.ToHexString(SHA256.HashData(data)), sha, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("SHA-256");
            var folder = Directory.CreateTempSubdirectory("NowLoot-").FullName;
            var path = Path.Combine(folder, "NowLoot-Setup.exe");
            using (var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read)) file.Write(data);
            MessageBox.Show(this, L("SHA-256 проверен. Закройте NowLoot и запустите установщик из открывшейся папки.", "SHA-256 verified. Close NowLoot and run setup from the folder."), "NowLoot");
            Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true });
        }
        catch (Exception e) { if (manual) Popup(e.Message); else update = "GitHub · —"; }
        finally { checking = false; }
    }
}
