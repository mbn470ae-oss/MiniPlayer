using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

// Checks GitHub Releases every hour. Only updates signed with your private key are installed.
static class Updater
{
    static readonly string Home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "MiniPlayer", "MiniPlayer.exe");

    static string Embedded(string name)
    {
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
        return s == null ? null : new StreamReader(s).ReadToEnd().Trim();
    }

    public static void Start(Func<bool> idle, Func<string> lang, Action quit)
    {
        try { ShowNotes(lang()); } catch { }
        string[] ready = null;
        bool busy = false;
        DateTime next = DateTime.Now.AddSeconds(30), quietSince = DateTime.Now;
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        timer.Tick += async (_, _) =>
        {
            if (!idle()) quietSince = DateTime.Now;
            if (ready != null)
            {
                // install only after 30 quiet seconds
                if ((DateTime.Now - quietSince).TotalSeconds < 30) return;
                timer.Stop();
                try { Install(ready); quit(); }
                catch (Exception ex) { Log(ex); ready = null; timer.Start(); }
                return;
            }
            if (busy || DateTime.Now < next) return;
            busy = true;
            next = DateTime.Now.AddHours(1);
            try { ready = await Task.Run(() => Download()); }
            catch (Exception ex) { Log(ex); } // offline: try again next hour
            busy = false;
        };
        timer.Start();
    }

    static void Log(Exception ex)
    {
        try { File.WriteAllText(Path.Combine(Voice.Data, "update-error.txt"), ex.ToString()); } catch { }
    }

    // returns the release notes (English, Persian) once a verified new exe is waiting
    static async Task<string[]> Download()
    {
        string repo = Embedded("repo.txt"), publicKey = Embedded("public.pem");
        if (repo == null || publicKey == null) return null;
        var latest = $"https://github.com/{repo}/releases/latest/download/";
        using var http = new HttpClient();
        using var json = JsonDocument.Parse(await http.GetStringAsync(latest + "version.json"));
        var m = json.RootElement;
        string version = m.GetProperty("version").GetString(), sha = m.GetProperty("sha256").GetString(),
            en = m.GetProperty("en").GetString(), fa = m.GetProperty("fa").GetString();
        if (new Version(version) <= Assembly.GetExecutingAssembly().GetName().Version) return null;

        using var key = ECDsa.Create();
        key.ImportFromPem(publicKey);
        var signed = Encoding.UTF8.GetBytes($"{version}\n{sha}\n{en}\n{fa}");
        if (!key.VerifyData(signed, Convert.FromBase64String(m.GetProperty("signature").GetString()), HashAlgorithmName.SHA256))
            throw new Exception("Update signature is not valid");

        var fresh = Home + ".new"; // Program Files: only administrators can change it
        Directory.CreateDirectory(Path.GetDirectoryName(Home));
        using (var limit = new CancellationTokenSource(TimeSpan.FromHours(1)))
        using (var from = await http.GetStreamAsync(latest + "MiniPlayer.exe"))
        using (var to = File.Create(fresh))
            await from.CopyToAsync(to, limit.Token);
        using (var check = File.OpenRead(fresh))
            if (!Convert.ToHexString(SHA256.HashData(check)).Equals(sha, StringComparison.OrdinalIgnoreCase))
                throw new Exception("Downloaded file does not match");
        return new[] { en, fa };
    }

    static void Install(string[] notes)
    {
        var old = Home + ".old";
        if (File.Exists(old)) File.Delete(old);
        if (File.Exists(Home)) File.Move(Home, old); // a running exe can be renamed
        try { File.Move(Home + ".new", Home); }
        catch { if (File.Exists(old)) File.Move(old, Home); throw; }
        File.WriteAllText(Home + ".notes", JsonSerializer.Serialize(notes));
        Process.Start(new ProcessStartInfo(Home, "--updated") { UseShellExecute = false });
    }

    static void ShowNotes(string lang)
    {
        try { File.Delete(Home + ".old"); } catch { }
        var file = Home + ".notes";
        if (!File.Exists(file)) return;
        var notes = JsonSerializer.Deserialize<string[]>(File.ReadAllText(file));
        File.Delete(file);
        bool fa = lang == "fa";
        var card = new Window { WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent, Topmost = true,
            ShowActivated = false, ShowInTaskbar = false, Width = 400, SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterScreen, FontFamily = fa ? Config.Vazir : new FontFamily("Segoe UI") };
        var list = new StackPanel { FlowDirection = fa ? FlowDirection.RightToLeft : FlowDirection.LeftToRight };
        list.Children.Add(new TextBlock { Text = fa ? "برنامه به‌روز شد" : "App updated", FontSize = 18, FontWeight = FontWeights.Bold, Foreground = Brushes.White });
        list.Children.Add(new TextBlock { Text = notes[fa ? 1 : 0], TextWrapping = TextWrapping.Wrap, Foreground = Brushes.White, Opacity = .75, Margin = new(0, 10, 0, 14) });
        var ok = new Button { Content = fa ? "باشه" : "OK", Padding = new(20, 5, 20, 5), HorizontalAlignment = HorizontalAlignment.Left };
        ok.Click += (_, _) => card.Close();
        list.Children.Add(ok);
        card.Content = new Border { CornerRadius = new(20), Padding = new(22), Child = list, BorderThickness = new(1),
            BorderBrush = new SolidColorBrush(Color.FromArgb(60, 255, 255, 255)), Background = new SolidColorBrush(Color.FromRgb(24, 22, 32)) };
        card.Show();
    }
}
