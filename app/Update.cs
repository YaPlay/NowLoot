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
            http.DefaultRequestHeaders.UserAgent.ParseAdd("NowLoot/0.2.8");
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
            var folder = Directory.CreateTempSubdirectory("NowLoot-").FullName;
            var path = Path.Combine(folder, "NowLoot-Setup.exe");
            using var download = await http.GetAsync($"https://github.com/YaPlay/NowLoot/releases/download/{tag}/NowLoot-Setup.exe", HttpCompletionOption.ResponseHeadersRead);
            download.EnsureSuccessStatusCode();
            var length = download.Content.Headers.ContentLength;
            if (length > 180000000) throw new InvalidDataException("Installer too large");
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            await using (var input = await download.Content.ReadAsStreamAsync())
            await using (var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true))
            {
                var buffer = new byte[81920]; long total = 0; int lastPercent = -1, read;
                while ((read = await input.ReadAsync(buffer)) > 0)
                {
                    total += read;
                    if (total > 180000000) throw new InvalidDataException("Installer too large");
                    hash.AppendData(buffer, 0, read); await file.WriteAsync(buffer.AsMemory(0, read));
                    int percent = length > 0 ? (int)(total * 100 / length.Value) : 0;
                    if (percent / 5 != lastPercent / 5 || lastPercent < 0) { lastPercent = percent; update = L("Загрузка ", "Downloading ") + percent + "%"; Draw(); }
                }
            }
            if (!string.Equals("sha256:" + Convert.ToHexString(hash.GetHashAndReset()), sha, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("SHA-256");
            update = L("Установка…", "Installing…"); Draw();
            var process = Process.Start(new ProcessStartInfo(path, "--update --wait-pid " + Environment.ProcessId) { UseShellExecute = true });
            if (process == null) throw new InvalidOperationException("Installer could not start");
            Close();
        }
        catch (Exception e) { if (manual) Popup(e.Message); else update = "GitHub · —"; }
        finally { checking = false; }
    }
}
