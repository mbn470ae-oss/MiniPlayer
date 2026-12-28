using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NAudio.Wave;
using Vosk;

// Offline voice control, English and Persian. Modes: wake word, hold key, toggle key, always.
static class Voice
{
    static readonly Dictionary<string, int> Numbers = new();
    static readonly object Gate = new();
    static readonly Dictionary<string, Model> Models = new();
    static WaveInEvent mic;
    static Timer keys;
    static volatile bool active;
    public static readonly string Data = Directory.CreateDirectory(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "MiniPlayer")).FullName;

    const string En = "zero one two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen sixteen seventeen eighteen nineteen twenty thirty forty fifty sixty seventy eighty ninety hundred";
    const string Fa = "صفر یک دو سه چهار پنج شش هفت هشت نه ده یازده دوازده سیزده چهارده پانزده شانزده هفده هجده نوزده بیست سی چهل پنجاه شصت هفتاد هشتاد نود صد";

    [DllImport("user32.dll")]
    static extern short GetAsyncKeyState(int key);
    static bool Down(int key) => (GetAsyncKeyState(key) & 0x8000) != 0;

    static void Add(string words, params int[] values)
    {
        var w = words.Split(' ');
        for (int i = 0; i < w.Length; i++) Numbers[w[i]] = values[i];
    }

    // the models live inside the exe; Vosk needs real files, so unpack them once
    static string Unpack()
    {
        var dir = Path.Combine(Data, "models");
        var old = Path.Combine(dir, "fa"); // the previous Persian model
        if (Directory.Exists(old)) Directory.Delete(old, true);
        foreach (var (lang, folder) in new[] { ("en", "en"), ("fa", "fa-0.42") })
        {
            var target = Path.Combine(dir, folder);
            if (File.Exists(Path.Combine(target, "ready"))) continue;
            if (Directory.Exists(target)) Directory.Delete(target, true);
            using var packed = typeof(Voice).Assembly.GetManifestResourceStream(lang + ".br");
            using var reader = new BinaryReader(new BrotliStream(packed, CompressionMode.Decompress));
            for (var file = reader.ReadString(); file.Length > 0; file = reader.ReadString())
            {
                var path = Path.Combine(target, file);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllBytes(path, reader.ReadBytes(reader.ReadInt32()));
            }
            File.WriteAllText(Path.Combine(target, "ready"), "");
        }
        return dir;
    }

    public static void Stop()
    {
        keys?.Dispose(); keys = null; active = false;
        var old = mic;
        mic = null;
        try { old?.StopRecording(); old?.Dispose(); } catch { }
    }

    static IEnumerable<string> Phrases(string list) => list.Split(new[] { ',', '،' }).Select(Norm).Where(p => p.Length > 0);

    public static void Start(Config cfg, Action<string, int, string> run)
    {
        lock (Gate)
        {
            try
            {
                Stop();
                if (!cfg.Listen || !cfg.Enabled) return;
                if (Numbers.Count == 0)
                {
                    var values = Enumerable.Range(0, 20).Concat(new[] { 20, 30, 40, 50, 60, 70, 80, 90, 100 }).ToArray();
                    Add(En, values);
                    Add(Fa, values);
                    Add("شیش پونزده شونزده هیجده", 6, 15, 16, 18);
                }
                bool keyed = cfg.Mode is "hold" or "toggle", always = cfg.Mode == "always", wake = cfg.Mode == "wake";

                var map = new Dictionary<string, string>();
                foreach (var words in new[] { cfg.En, cfg.Fa })
                    foreach (var (cmd, text) in words)
                        foreach (var phrase in Phrases(text)) map[phrase] = cmd;
                // short forms; they sound like English "back", so the Persian engine must know them too
                map.TryAdd("بعد", "next");
                map.TryAdd("قبل", "prev");
                // longest first, so "hey player" is tried before "player"
                var wakes = Phrases(cfg.WakeEn).Concat(Phrases(cfg.WakeFa)).OrderByDescending(w => w.Length).ToArray();

                var dir = Unpack();
                Model Load(string lang) => Models.TryGetValue(lang, out var m) ? m : (Models[lang] = new Model(Path.Combine(dir, lang == "fa" ? "fa-0.42" : lang)));
                var json = new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
                VoskRecognizer Make(string lang, Dictionary<string, string> words, string wakeWords, string numbers)
                {
                    var phrases = words.Values.SelectMany(Phrases).Concat(wake ? Phrases(wakeWords) : Enumerable.Empty<string>())
                        .Concat(numbers.Split(' ')).Append("[unk]").Distinct();
                    var r = new VoskRecognizer(Load(lang), 16000, JsonSerializer.Serialize(phrases, json));
                    r.SetWords(true);
                    return r;
                }
                var list = new[] { Make("en", cfg.En, cfg.WakeEn, En), Make("fa", cfg.Fa, cfg.WakeFa, Fa + " و بعد قبل") };

                var now = new WaveInEvent { WaveFormat = new WaveFormat(16000, 1), BufferMilliseconds = 50, NumberOfBuffers = 8 };
                mic = now;
                var before = new Queue<byte[]>();
                int open = 0, tail = 0, hush = 0, same = 0;
                double loudest = 0;
                string last = "";
                double recent = 0, floor = 0;
                DateTime quiet = default, armed = default;
                (string cmd, int n, string heard, double rank) best = default;
                // you asked for attention (key or wake word): accept more; always on: be strict
                double needed = keyed ? .45 : always ? .65 : .55;

                void Report(string result, bool persian)
                {
                    using var j = JsonDocument.Parse(result);
                    if (!j.RootElement.TryGetProperty("result", out var found) || DateTime.Now < quiet) return;
                    double score = found.EnumerateArray().Where(w => w.GetProperty("word").GetString() != "[unk]")
                        .Select(w => w.GetProperty("conf").GetDouble()).DefaultIfEmpty(0).Average();
                    if (score < needed) return;
                    var heard = j.RootElement.GetProperty("text").GetString();
                    var text = Norm(heard);
                    bool woke = false;
                    if (wake)
                    {
                        var hit = wakes.FirstOrDefault(w => text == w || text.StartsWith(w + " "));
                        if (hit != null) { woke = true; text = text.Substring(hit.Length).Replace("[unk]", "").Trim(); }
                        else if (DateTime.Now > armed) return;
                    }
                    var (cmd, n) = woke && text.Length == 0 ? ("wake", 0) : Match(text, map, keyed || woke);
                    // a command beats a bare wake word; Persian wins close calls between the two languages
                    double rank = score + (cmd == "wake" ? 0 : 1) + (persian ? .15 : 0);
                    if (cmd != null && rank > best.rank) best = (cmd, n, heard, rank);
                }
                bool IsCommand(string t)
                {
                    if (wake)
                    {
                        var hit = wakes.FirstOrDefault(w => t.StartsWith(w + " "));
                        if (hit != null) t = t.Substring(hit.Length);
                        else if (DateTime.Now > armed) return false;
                    }
                    return Match(t.Replace("[unk]", "").Trim(), map, true).cmd != null;
                }
                void Feed(byte[] data)
                {
                    for (int k = 0; k < 2; k++)
                        if (list[k].AcceptWaveform(data, data.Length)) Report(list[k].Result(), k == 1);
                }
                void Flush()
                {
                    for (int k = 0; k < 2; k++) Report(list[k].FinalResult(), k == 1);
                }
                now.DataAvailable += (_, e) =>
                {
                    var data = e.Buffer.AsSpan(0, e.BytesRecorded).ToArray();
                    int peak = 0;
                    for (int i = 0; i + 1 < data.Length; i += 2) peak = Math.Max(peak, Math.Abs((int)BitConverter.ToInt16(data, i)));
                    floor = floor * .975 + peak * .025;
                    bool hear;
                    if (keyed)
                    {
                        // nothing is recognized until the key says so
                        if (active) tail = 5;
                        hear = active || tail-- > 0;
                    }
                    else hear = peak > (always ? Math.Max(600, floor * 1.5) : 350);

                    if (hear)
                    {
                        recent = Math.Max(peak, recent * .95);
                        open = keyed ? 2 : 10;
                    }
                    double gain = Math.Clamp(12000 / Math.Max(recent, 1), 1, 8);
                    for (int i = 0; i + 1 < data.Length; i += 2)
                    {
                        var s = (short)Math.Clamp(BitConverter.ToInt16(data, i) * gain, short.MinValue, short.MaxValue);
                        data[i] = (byte)s; data[i + 1] = (byte)(s >> 8);
                    }
                    if (open > 0)
                    {
                        while (before.Count > 0) Feed(before.Dequeue());
                        Feed(data);
                        // don't wait for long silence: finish once a full command is there and the voice drops
                        bool complete = false;
                        var live = "";
                        foreach (var r in list)
                        {
                            using var p = JsonDocument.Parse(r.PartialResult());
                            var t = Norm(p.RootElement.GetProperty("partial").GetString());
                            live += t + "|";
                            complete |= IsCommand(t);
                        }
                        same = complete && live == last ? same + 1 : 0;
                        last = live;
                        loudest = Math.Max(peak, loudest * .98);
                        hush = peak < loudest * .4 ? hush + 1 : 0;
                        bool done = complete && (hush >= 4 || same >= 10); // 0.2 s drop, or 0.5 s unchanged in noise
                        if (done) open = 0; else open--;
                        if (open == 0) { Flush(); hush = same = 0; loudest = 0; }
                    }
                    else
                    {
                        before.Enqueue(data);
                        if (before.Count > 6) before.Dequeue();
                    }
                    if (best.cmd != null)
                    {
                        if (open > 0) Flush(); // let both languages answer before choosing
                        bool bare = best.cmd == "wake";
                        armed = bare ? DateTime.Now.AddSeconds(5) : default;
                        run(best.cmd, best.n, best.heard);
                        quiet = DateTime.Now.AddMilliseconds(bare ? 150 : 500);
                        best = default;
                    }
                };
                // restart if Windows stops the microphone, unless we stopped it
                now.RecordingStopped += async (_, _) =>
                {
                    await Task.Delay(2000);
                    if (mic == now) try { now.StartRecording(); } catch { }
                };
                now.StartRecording();

                if (keyed)
                {
                    bool wheel = cfg.KeyCode >= 0x1000, was = false;
                    if (wheel) Wheel.Start();
                    int Turns() => cfg.KeyCode == 0x1000 ? Wheel.Ups : Wheel.Downs;
                    int seen = Turns();
                    DateTime turned = default;
                    keys = new Timer(_ =>
                    {
                        bool mods = ((cfg.KeyMods & 1) == 0 || Down(0x12)) && ((cfg.KeyMods & 2) == 0 || Down(0x11))
                            && ((cfg.KeyMods & 4) == 0 || Down(0x10)) && ((cfg.KeyMods & 8) == 0 || Down(0x5B) || Down(0x5C));
                        bool down, pressed;
                        if (wheel)
                        {
                            int count = Turns();
                            bool tick = count != seen && mods;
                            seen = count;
                            // one scroll gesture counts as one press; "hold" lasts 3 seconds after it
                            pressed = tick && (DateTime.Now - turned).TotalMilliseconds > 400;
                            if (tick) turned = DateTime.Now;
                            down = (DateTime.Now - turned).TotalSeconds < 3;
                        }
                        else
                        {
                            down = Down(cfg.KeyCode) && mods; // keyboard keys and mouse buttons
                            pressed = down && !was;
                            was = down;
                        }
                        bool next = cfg.Mode == "hold" ? down : pressed ? !active : active;
                        if (next == active) return;
                        active = next;
                        run("listen", next ? 1 : 0, "");
                    }, null, 0, 30);
                }
            }
            catch (Exception ex) { File.WriteAllText(Path.Combine(Data, "voice-error.txt"), ex.ToString()); }
        }
    }

    // same spelling for Arabic/Persian letters and half-spaces
    static string Norm(string s) => string.Join(" ", s.ToLowerInvariant().Replace('ي', 'ی').Replace('ك', 'ک').Replace('\u200c', ' ')
        .Split(' ', StringSplitOptions.RemoveEmptyEntries));

    // The whole sentence must be a command, so words inside song lyrics are ignored
    static (string cmd, int n) Match(string text, Dictionary<string, string> map, bool lenient)
    {
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
        if (lenient) words.RemoveAll(w => w == "[unk]");
        else if (words.Count(w => w == "[unk]") == 1) words.Remove("[unk]");
        if (map.TryGetValue(string.Join(" ", words), out var cmd) && cmd != "volume") return (cmd, 0);
        var nums = words.Where(Numbers.ContainsKey).Select(w => Numbers[w]).ToList();
        var rest = string.Join(" ", words.Where(w => w != "و" && !Numbers.ContainsKey(w)));
        if (nums.Count > 0 && map.TryGetValue(rest, out cmd) && cmd == "volume") return (cmd, Math.Min(100, nums.Sum()));
        return (null, 0);
    }
}
