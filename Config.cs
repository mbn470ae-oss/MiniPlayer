using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Windows.Media;

class Config
{
    public bool Enabled { get; set; } = true;
    public bool Listen { get; set; } = true;
    public bool Startup { get; set; } = true;
    public bool Animations { get; set; } = true;
    public bool Glow { get; set; } = true;
    public bool Flow { get; set; }
    public bool HelpSeen { get; set; }
    public string Mode { get; set; } = "wake";
    public int KeyCode { get; set; } = 0xA3; // right Ctrl
    public int KeyMods { get; set; }
    public string WakeEn { get; set; } = "hey player, okay player";
    public string WakeFa { get; set; } = "هی ضبط, هی پلیر";
    public string FlowStyle { get; set; } = "flow";
    public string GlowStyle { get; set; } = "classic";
    public double Sensitivity { get; set; } = 1;
    public double Brightness { get; set; } = 1;
    public double Power { get; set; } = 1;
    public string Lang { get; set; } = "en";
    public double? X { get; set; }
    public double Y { get; set; }
    public double Scale { get; set; } = 1;
    public Dictionary<string, string> En { get; set; } = new()
    {
        ["next"] = "next", ["prev"] = "back, previous", ["play"] = "play, resume", ["pause"] = "pause, stop",
        ["mute"] = "mute", ["unmute"] = "unmute", ["up"] = "volume up", ["down"] = "volume down", ["volume"] = "volume"
    };
    public Dictionary<string, string> Fa { get; set; } = new()
    {
        ["next"] = "بعدی, آهنگ بعدی, بزن بعدی", ["prev"] = "قبلی, آهنگ قبلی, برگرد",
        ["play"] = "پخش کن, پخش, ادامه بده, ادامه", ["pause"] = "نگه دار, استپ, توقف, وایسا",
        ["mute"] = "بی صدا, قطع صدا, ساکت شو", ["unmute"] = "وصل صدا, صدا وصل",
        ["up"] = "صدا زیاد, صدا بیشتر, صدا رو زیاد کن", ["down"] = "صدا کم, صدا کمتر, صدا رو کم کن",
        ["volume"] = "صدا, ولوم"
    };

    public static FontFamily Vazir => new(new Uri("pack://application:,,,/"), "./Fonts/#Vazirmatn");
    static string Store => Path.Combine(Voice.Data, "settings.json");
    public static Config Load()
    {
        try { return JsonSerializer.Deserialize<Config>(File.ReadAllText(Store)) ?? new(); }
        catch { return new(); }
    }
    public void Save() => File.WriteAllText(Store, JsonSerializer.Serialize(this));
    public Config Clone() => JsonSerializer.Deserialize<Config>(JsonSerializer.Serialize(this));
}
