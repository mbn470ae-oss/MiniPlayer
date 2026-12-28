using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using NAudio.CoreAudioApi;
using Windows.Media.Control;
using Session = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using Status = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus;

// What is playing (Windows media controls) and that app's own volume
class Track
{
    GlobalSystemMediaTransportControlsSessionManager mgr;
    Session cur;
    List<AudioSessionControl> audio = new();
    DateTime changed, audioAt;
    string audioFor;
    readonly Dictionary<int, string> names = new();
    readonly Dictionary<string, (AudioSessionControl s, float v, bool m)> original = new();

    void Remember()
    {
        foreach (var a in audio)
            original.TryAdd(a.GetSessionInstanceIdentifier, (a, a.SimpleAudioVolume.Volume, a.SimpleAudioVolume.Mute));
    }

    // on close: volume and mute go back to how they were, and the music pauses
    public async Task Reset()
    {
        foreach (var o in original.Values)
            try { o.s.SimpleAudioVolume.Volume = o.v; o.s.SimpleAudioVolume.Mute = o.m; } catch { }
        try { if (cur != null) await cur.TryPauseAsync(); } catch { }
    }

    [DllImport("user32.dll")]
    static extern void keybd_event(byte key, byte scan, uint flags, UIntPtr extra);

    // long-paused apps can ignore the request, so fall back to the keyboard's Play/Pause key
    async void Resume()
    {
        try
        {
            if (cur != null) await cur.TryPlayAsync();
            await Task.Delay(1200);
            await Refresh();
            if (Playing) return;
        }
        catch { }
        keybd_event(0xB3, 0, 1, UIntPtr.Zero);
        keybd_event(0xB3, 0, 3, UIntPtr.Zero);
    }
    public string Title = "", Artist = "";
    public BitmapImage Art;

    static bool Is(Session s, Status st) => s?.GetPlaybackInfo()?.PlaybackStatus == st;
    public bool Playing => Is(cur, Status.Playing);
    public bool AnyPlaying;
    public string Pinned; // the app chosen in the switcher, null = automatic
    public string Source => cur?.SourceAppUserModelId;
    readonly MMDeviceEnumerator devices = new();

    // choosing an app pauses the others, then starts the chosen one
    public async Task Switch(string id)
    {
        Pinned = id;
        if (id == null || mgr == null) return;
        var all = mgr.GetSessions();
        foreach (var s in all)
            if (s.SourceAppUserModelId != id && Is(s, Status.Playing))
                try { await s.TryPauseAsync(); } catch { }
        var target = all.FirstOrDefault(s => s.SourceAppUserModelId == id);
        if (target != null) try { await target.TryPlayAsync(); } catch { }
    }

    public static string Friendly(string id)
    {
        if (string.IsNullOrEmpty(id)) return "";
        var low = id.ToLower();
        foreach (var (key, name) in new[] { ("spotify", "Spotify"), ("telegram", "Telegram"), ("chrome", "Chrome"), ("msedge", "Edge"),
            ("firefox", "Firefox"), ("308046b0af4a39cb", "Firefox"), ("zunemusic", "Media Player"), ("vlc", "VLC") })
            if (low.Contains(key)) return name;
        var last = id.Split('\\', '!')[^1];
        return last.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? last[..^4] : last;
    }

    public async Task<List<(string Id, string Song, bool Playing)>> Sources()
    {
        var found = new List<(string Id, string Song, bool Playing)>();
        if (mgr == null) return found;
        foreach (var s in mgr.GetSessions())
        {
            var song = "";
            try { song = (await s.TryGetMediaPropertiesAsync()).Title; } catch { }
            found.Add((s.SourceAppUserModelId, song, Is(s, Status.Playing)));
        }
        return found;
    }
    public bool Paused => Is(cur, Status.Paused);

    public async Task Refresh()
    {
        mgr ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
        var all = mgr.GetSessions();
        string last = cur?.SourceAppUserModelId;
        AnyPlaying = all.Any(s => Is(s, Status.Playing));
        cur = all.FirstOrDefault(s => s.SourceAppUserModelId == Pinned)
           ?? all.FirstOrDefault(s => Is(s, Status.Playing) && s.SourceAppUserModelId == last)
           ?? all.FirstOrDefault(s => Is(s, Status.Playing))
           ?? all.FirstOrDefault(s => s.SourceAppUserModelId == last)
           ?? mgr.GetCurrentSession();
        if (cur == null) { audio.Clear(); return; }
        // listing processes is costly: only on a new app, or every 3 seconds
        if (cur.SourceAppUserModelId != audioFor || (DateTime.Now - audioAt).TotalSeconds > 3)
        {
            FindAudio();
            audioFor = cur.SourceAppUserModelId; audioAt = DateTime.Now;
        }

        var p = await cur.TryGetMediaPropertiesAsync();
        if (p.Title != Title || p.Artist != Artist) { Title = p.Title; Artist = p.Artist; Art = null; changed = DateTime.Now; }
        // the cover often arrives a moment after the title
        if (p.Thumbnail != null && (Art == null || (DateTime.Now - changed).TotalSeconds < 3))
        {
            try
            {
                using var src = await p.Thumbnail.OpenReadAsync();
                var ms = new MemoryStream();
                await src.AsStreamForRead().CopyToAsync(ms);
                ms.Position = 0;
                var b = new BitmapImage();
                b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.DecodePixelWidth = 160; b.StreamSource = ms; b.EndInit();
                b.Freeze();
                Art = b;
            }
            catch { }
        }
    }

    void FindAudio()
    {
        var sessions = devices.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia).AudioSessionManager.Sessions;
        var id = cur.SourceAppUserModelId.ToLower().Replace("zunemusic", "media.player").Replace("308046b0af4a39cb", "firefox");
        var found = new List<AudioSessionControl>();
        for (int i = 0; i < sessions.Count; i++)
        {
            try
            {
                int pid = (int)sessions[i].GetProcessID;
                // asking Windows for a process name is slow, so remember it
                if (!names.TryGetValue(pid, out var name)) names[pid] = name = Process.GetProcessById(pid).ProcessName.ToLower();
                if (name.Length > 2 && name != "idle" && id.Contains(name)) found.Add(sessions[i]);
            }
            catch { }
        }
        audio = found;
    }

    public int Volume => audio.Count > 0 ? (int)Math.Round(audio[0].SimpleAudioVolume.Volume * 100) : -1;
    public float Peak => audio.Count > 0 ? audio.Max(a => a.AudioMeterInformation.MasterPeakValue) : 0;
    public void SetVolume(int v) { Remember(); foreach (var a in audio) a.SimpleAudioVolume.Volume = Math.Clamp(v, 0, 100) / 100f; }

    public void Do(string cmd, int value = 0)
    {
        switch (cmd)
        {
            case "next": _ = cur?.TrySkipNextAsync(); break;
            case "prev": _ = cur?.TrySkipPreviousAsync(); break;
            case "toggle": _ = cur?.TryTogglePlayPauseAsync(); break;
            case "play": Resume(); break;
            case "pause": _ = cur?.TryPauseAsync(); break;
            case "volume": SetVolume(value); break;
            case "up": if (Volume >= 0) SetVolume(Volume + 10); break;
            case "down": if (Volume >= 0) SetVolume(Volume - 10); break;
            case "mute": Remember(); foreach (var a in audio) a.SimpleAudioVolume.Mute = true; break;
            case "unmute": Remember(); foreach (var a in audio) a.SimpleAudioVolume.Mute = false; break;
        }
    }
}
