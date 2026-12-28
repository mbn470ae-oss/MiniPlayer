using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

class Settings : Window
{
    readonly Player player;
    Config draft;
    Slider x, y, zoom;
    Button move;
    bool syncing, waiting;
    Button bind;

    string KeyName() => T("Listening key: ", "کلید گوش دادن: ") + (draft.KeyMods == 0 ? "" : (ModifierKeys)draft.KeyMods + " + ") + draft.KeyCode switch
    {
        1 => "Left click", 2 => "Right click", 4 => "Middle click (wheel)", 5 => "Mouse 4 (back)", 6 => "Mouse 5 (forward)",
        0x1000 => "Scroll up", 0x1001 => "Scroll down",
        _ => KeyInterop.KeyFromVirtualKey(draft.KeyCode).ToString()
    };

    void Capture(int code)
    {
        waiting = false;
        draft.KeyCode = code;
        draft.KeyMods = (int)Keyboard.Modifiers;
        bind.Content = KeyName();
    }

    string T(string en, string fa) => draft.Lang == "fa" ? fa : en;

    public Settings(Player p, Config saved)
    {
        player = p; draft = saved.Clone();
        Width = 520; Height = 680; Topmost = true; WindowStartupLocation = WindowStartupLocation.CenterScreen;
        try
        {
            Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("pack://application:,,,/PresentationFramework.Fluent;component/Themes/Fluent.Dark.xaml") });
            Background = new SolidColorBrush(Color.FromRgb(24, 22, 32)); Foreground = Brushes.White;
        }
        catch { }
        Closed += (_, _) => { player.Editing = false; player.Place(); };
        PreviewKeyDown += (_, e) => { if (waiting) e.Handled = true; };
        PreviewKeyUp += (_, e) =>
        {
            if (!waiting) return;
            e.Handled = true;
            Capture(KeyInterop.VirtualKeyFromKey(e.Key == Key.System ? e.SystemKey : e.Key));
        };
        PreviewMouseDown += (_, e) =>
        {
            if (!waiting) return;
            e.Handled = true;
            Capture(e.ChangedButton switch { MouseButton.Left => 1, MouseButton.Right => 2, MouseButton.Middle => 4, MouseButton.XButton1 => 5, _ => 6 });
        };
        PreviewMouseWheel += (_, e) =>
        {
            if (!waiting) return;
            e.Handled = true;
            Capture(e.Delta > 0 ? 0x1000 : 0x1001);
        };
        Build();
    }

    void Build()
    {
        bool fa = draft.Lang == "fa";
        Title = T("MiniPlayer settings", "تنظیمات");
        FlowDirection = fa ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        FontFamily = fa ? Config.Vazir : new FontFamily("Segoe UI");
        var list = new StackPanel { Margin = new(20) };
        void Head(string s) => list.Children.Add(new TextBlock { Text = s, FontSize = 17, FontWeight = FontWeights.Bold, Margin = new(0, 16, 0, 6) });
        void Help(string s) => list.Children.Add(new TextBlock { Text = s, FontSize = 11.5, Opacity = .65, TextWrapping = TextWrapping.Wrap, Margin = new(0, 0, 0, 8) });
        Button Push(string s, Action a)
        {
            var b = new Button { Content = s, Padding = new(16, 6, 16, 6), Margin = new(0, 0, 8, 0) };
            b.Click += (_, _) => a();
            return b;
        }
        void Switch(string name, string help, bool on, Action<bool> set)
        {
            var c = new CheckBox { Content = name, IsChecked = on };
            c.Click += (_, _) => set(c.IsChecked == true);
            list.Children.Add(c); Help(help);
        }

        var langs = new StackPanel { Orientation = Orientation.Horizontal };
        langs.Children.Add(Push("English", () => { draft.Lang = "en"; Build(); }));
        langs.Children.Add(Push("فارسی", () => { draft.Lang = "fa"; Build(); }));
        list.Children.Add(langs);

        Head(T("Switches", "کلیدها"));
        Switch(T("Player", "پلیر"), T("Off hides the box and stops voice. Open MiniPlayer.exe again to get back here.", "خاموش: کادر و فرمان صوتی غیرفعال می‌شوند. برای برگشت، MiniPlayer.exe را دوباره اجرا کنید."), draft.Enabled, v => draft.Enabled = v);
        Switch(T("Voice control", "فرمان صوتی"), T("Off closes the microphone and saves CPU and memory.", "خاموش: میکروفون بسته می‌شود و مصرف کمتر می‌شود."), draft.Listen, v => draft.Listen = v);
        Switch(T("Start with Windows", "اجرا با ویندوز"), T("Runs as admin when you sign in.", "هنگام ورود به ویندوز با دسترسی ادمین اجرا می‌شود."), draft.Startup, v => draft.Startup = v);
        Switch(T("Animations", "انیمیشن"), T("Spinning cover and moving bars. Turn off to use less CPU.", "چرخش کاور و حرکت میله‌ها. خاموش کنید تا مصرف کم شود."), draft.Animations, v => draft.Animations = v);
        Switch(T("Glow", "درخشش"), T("The light behind the box. Turn off on old PCs.", "نور پشت کادر. برای کامپیوترهای قدیمی خاموش کنید."), draft.Glow, v => draft.Glow = v);

        Switch(T("Moving gradient", "گرادیان متحرک"), T("The colors inside the box slowly turn and speed up with the beat. Uses a little more CPU.", "رنگ‌های داخل کادر می‌چرخند و با ضرب آهنگ تندتر می‌شوند. کمی مصرف بیشتر دارد."), draft.Flow, v => draft.Flow = v);

        var moves = new WrapPanel { Margin = new(0, 0, 0, 4) };
        foreach (var (id, name) in new[] { ("flow", T("Flow", "جریان")), ("wave", T("Wave", "موج")), ("aurora", T("Aurora", "شفق")),
            ("orbit", T("Orbit", "مدار")), ("pulse", T("Pulse", "تپش")), ("lava", T("Lava", "گدازه")) })
        {
            var r = new RadioButton { Content = name, GroupName = "moves", IsChecked = draft.FlowStyle == id, Margin = new(0, 0, 16, 4) };
            r.Checked += (_, _) => draft.FlowStyle = id;
            moves.Children.Add(r);
        }
        list.Children.Add(moves);
        Help(T("Turn on Moving gradient, pick a style, then press Save.", "گرادیان متحرک را روشن کنید، یک مدل انتخاب کنید و ذخیره را بزنید."));

        Head(T("Glow style", "مدل درخشش"));
        var styles = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var (id, name) in new[] { ("classic", T("Classic", "کلاسیک")), ("soft", T("Soft (lighter on the PC)", "نرم (سبک‌تر)")) })
        {
            var r = new RadioButton { Content = name, IsChecked = draft.GlowStyle == id, Margin = new(0, 0, 16, 0) };
            r.Checked += (_, _) => draft.GlowStyle = id;
            styles.Children.Add(r);
        }
        list.Children.Add(styles);
        void Tune(string name, double min, double max, double value, Action<double> set)
        {
            list.Children.Add(new TextBlock { Text = name, Margin = new(0, 8, 0, 0) });
            var s = new Slider { Minimum = min, Maximum = max, Value = value, FlowDirection = FlowDirection.LeftToRight };
            s.ValueChanged += (_, _) => set(s.Value);
            list.Children.Add(s);
        }
        Tune(T("Beat sensitivity", "حساسیت به ضرب آهنگ"), .3, 3, draft.Sensitivity, v => draft.Sensitivity = v);
        Tune(T("Brightness", "روشنایی"), .2, 2, draft.Brightness, v => draft.Brightness = v);
        Tune(T("Power (size)", "قدرت (اندازه)"), .4, 1.6, draft.Power, v => draft.Power = v);
        Help(T("Press Save to see the change.", "برای دیدن تغییر، ذخیره را بزنید."));

        Head(T("Position and size", "مکان و اندازه"));
        Help(T("Press the button, drag the box with the mouse, roll the wheel to resize, then press it again to save. Or use the sliders and press Save.",
               "دکمه را بزنید، کادر را با موس بکشید، با غلتک اندازه را تغییر دهید و دوباره دکمه را بزنید تا ذخیره شود. یا از اسلایدرها استفاده کنید و ذخیره را بزنید."));
        move = Push(T("Move on screen", "جابه‌جایی روی صفحه"), ToggleMove);
        move.HorizontalAlignment = HorizontalAlignment.Left;
        list.Children.Add(move);
        Slider Bar(string name, double min, double max)
        {
            list.Children.Add(new TextBlock { Text = name, Margin = new(0, 8, 0, 0) });
            var s = new Slider { Minimum = min, Maximum = max, FlowDirection = FlowDirection.LeftToRight };
            s.ValueChanged += (_, _) => { if (!syncing) player.Place(x.Value, y.Value, zoom.Value); };
            list.Children.Add(s);
            return s;
        }
        syncing = true;
        x = Bar(T("Left / right", "چپ و راست"), SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth);
        y = Bar(T("Up / down", "بالا و پایین"), SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - 80);
        zoom = Bar(T("Size", "اندازه"), .6, 1.8);
        syncing = false;
        Sync();

        Head(T("Listening", "گوش دادن"));
        foreach (var (id, name, help) in new[] {
            ("wake", T("Wake word", "کلمهٔ بیدارباش"), T("Say the wake word, then the command (same sentence or within 5 seconds).", "کلمهٔ بیدارباش و سپس فرمان را بگویید (در همان جمله یا تا ۵ ثانیه).")),
            ("hold", T("Hold key", "نگه داشتن کلید"), T("Listens only while you hold the key.", "فقط وقتی کلید را نگه داشته‌اید گوش می‌دهد.")),
            ("toggle", T("Toggle key", "کلید روشن/خاموش"), T("Press once to listen, press again to stop.", "یک بار بزنید تا گوش دهد، دوباره بزنید تا متوقف شود.")),
            ("always", T("Always listening (low power)", "همیشه گوش بده (کم‌مصرف)"), T("No wake word. Uses less CPU, so speak clearly and close to the mic.", "بدون کلمهٔ بیدارباش. مصرف کمتر دارد؛ واضح و نزدیک میکروفون صحبت کنید.")) })
        {
            var r = new RadioButton { Content = name, GroupName = "mode", IsChecked = draft.Mode == id };
            r.Checked += (_, _) => draft.Mode = id;
            list.Children.Add(r);
            Help(help);
        }
        waiting = false;
        bind = new Button { Content = KeyName(), Padding = new(16, 6, 16, 6), HorizontalAlignment = HorizontalAlignment.Left };
        bind.Click += (_, _) => { waiting = true; bind.Content = T("Press a key, mouse button or scroll…", "یک کلید یا دکمهٔ موس بزنید یا اسکرول کنید…"); };
        list.Children.Add(bind);
        Help(T("For Hold and Toggle. Click here, then press any key or mouse button, or turn the wheel. Then Save. With the wheel, Hold listens for 3 seconds. Avoid left and right click: they fire all the time.", "برای حالت‌های کلید. کلیک کنید، سپس یک کلید یا دکمهٔ موس بزنید یا اسکرول کنید و ذخیره کنید. با اسکرول، حالت نگه داشتن ۳ ثانیه گوش می‌دهد. کلیک چپ و راست مناسب نیستند."));
        list.Children.Add(new TextBlock { Text = T("Wake words", "کلمه‌های بیدارباش"), Margin = new(0, 6, 0, 2) });
        var wakes = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2 };
        var wakeEn = new TextBox { Text = draft.WakeEn, FlowDirection = FlowDirection.LeftToRight, Margin = new(0, 0, 6, 0) };
        var wakeFa = new TextBox { Text = draft.WakeFa, FlowDirection = FlowDirection.RightToLeft };
        wakeEn.TextChanged += (_, _) => draft.WakeEn = wakeEn.Text;
        wakeFa.TextChanged += (_, _) => draft.WakeFa = wakeFa.Text;
        wakes.Children.Add(wakeEn); wakes.Children.Add(wakeFa); list.Children.Add(wakes);

        Head(T("Voice words", "کلمه‌های فرمان"));
        Help(T("English on the left, Persian on the right. Separate several words with commas. Use common words: unknown words are not recognized. For an exact volume, say the volume word and a number.",
               "راست به چپ: انگلیسی، سپس فارسی. چند کلمه را با ویرگول جدا کنید. از کلمه‌های رایج استفاده کنید. برای تنظیم دقیق، کلمهٔ صدا و یک عدد بگویید."));
        foreach (var (key, en, per) in new[] { ("next", "Next", "بعدی"), ("prev", "Back", "قبلی"), ("play", "Play", "پخش"), ("pause", "Pause", "توقف"), ("mute", "Mute", "بی‌صدا"), ("unmute", "Unmute", "وصل صدا"), ("up", "Volume up", "صدا زیاد"), ("down", "Volume down", "صدا کم"), ("volume", "Volume + number", "صدا + عدد") })
        {
            list.Children.Add(new TextBlock { Text = T(en, per), Margin = new(0, 6, 0, 2) });
            var row = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2 };
            var a = new TextBox { Text = draft.En.GetValueOrDefault(key, ""), FlowDirection = FlowDirection.LeftToRight, Margin = new(0, 0, 6, 0) };
            var b = new TextBox { Text = draft.Fa.GetValueOrDefault(key, ""), FlowDirection = FlowDirection.RightToLeft };
            a.TextChanged += (_, _) => draft.En[key] = a.Text;
            b.TextChanged += (_, _) => draft.Fa[key] = b.Text;
            row.Children.Add(a); row.Children.Add(b); list.Children.Add(row);
        }

        var ends = new StackPanel { Orientation = Orientation.Horizontal, Margin = new(20, 8, 20, 16) };
        ends.Children.Add(Push(T("Save", "ذخیره"), () => { Save(); Close(); }));
        ends.Children.Add(Push(T("Reset all", "بازنشانی"), () => { draft = new Config { Lang = draft.Lang, HelpSeen = true }; player.Use(draft.Clone()); Build(); }));
        var page = new DockPanel();
        DockPanel.SetDock(ends, Dock.Bottom);
        page.Children.Add(ends);
        page.Children.Add(new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        Content = page;
    }

    public void Sync()
    {
        syncing = true;
        x.Value = player.CenterX; y.Value = player.Top; zoom.Value = player.Zoom;
        syncing = false;
    }

    void ToggleMove()
    {
        player.Editing = !player.Editing;
        move.Content = player.Editing ? T("Save position", "ذخیرهٔ مکان") : T("Move on screen", "جابه‌جایی روی صفحه");
        if (!player.Editing) Save();
    }

    void Save()
    {
        draft.X = x.Value; draft.Y = y.Value; draft.Scale = zoom.Value;
        // untouched default position stays centred on any screen
        if (Math.Abs(x.Value - SystemParameters.PrimaryScreenWidth / 2) < 1) draft.X = null;
        player.Use(draft.Clone());
    }
}
