using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

// Short "how it works" card, shown once on the first start
class Welcome : Window
{
    string lang;

    public Welcome(Player player, Config cfg)
    {
        lang = cfg.Lang;
        cfg.HelpSeen = true; cfg.Save();
        WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; Topmost = true;
        Width = 430; SizeToContent = SizeToContent.Height; WindowStartupLocation = WindowStartupLocation.CenterScreen;
        MouseLeftButtonDown += (_, _) => DragMove();
        Closed += (_, _) => { var next = player.Current.Clone(); next.Lang = lang; next.HelpSeen = true; player.Use(next); };
        Build();
    }

    void Build()
    {
        bool fa = lang == "fa";
        string T(string en, string per) => fa ? per : en;
        var list = new StackPanel { FlowDirection = fa ? FlowDirection.RightToLeft : FlowDirection.LeftToRight };
        TextBlock Line(string s, double size, double opacity, Thickness margin)
        {
            var t = new TextBlock { Text = s, FontSize = size, Opacity = opacity, Margin = margin, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap };
            list.Children.Add(t);
            return t;
        }
        Button Push(string s, System.Action click)
        {
            var b = new Button { Content = s, Padding = new(18, 6, 18, 6), Margin = new(0, 0, 8, 0), Cursor = Cursors.Hand };
            b.Click += (_, _) => click();
            return b;
        }

        var langs = new StackPanel { Orientation = Orientation.Horizontal };
        langs.Children.Add(Push("English", () => { lang = "en"; Build(); }));
        langs.Children.Add(Push("فارسی", () => { lang = "fa"; Build(); }));
        list.Children.Add(langs);
        Line(T("How MiniPlayer works", "MiniPlayer چطور کار می‌کند"), 19, 1, new(0, 14, 0, 10)).FontWeight = FontWeights.Bold;
        foreach (var (head, text) in new[] {
            (T("The box", "کادر"), T("It appears when music plays. Move the mouse over it for all the controls.", "با پخش آهنگ ظاهر می‌شود. موس را روی آن ببرید تا دکمه‌ها باز شوند.")),
            (T("Switch apps", "تعویض برنامه"), T("Click the app name above the song to choose Spotify, Telegram and so on.", "روی نام برنامه بالای آهنگ کلیک کنید و اسپاتیفای، تلگرام و… را انتخاب کنید.")),
            (T("Voice", "فرمان صوتی"), T("Say “hey player”, then next, back, play, pause or volume fifty.", "بگویید «هی ضبط» و سپس بعدی، قبلی، پخش، استپ یا صدا پنجاه.")),
            (T("Settings", "تنظیمات"), T("The gear changes the look, position, words and listening keys.", "چرخ‌دنده ظاهر، مکان، کلمه‌ها و کلیدها را تغییر می‌دهد.")),
            (T("Close", "بستن"), T("The ✕ restores the volume and pauses the music.", "دکمهٔ ✕ صدا را برمی‌گرداند و آهنگ را متوقف می‌کند.")) })
        {
            Line(head, 13.5, 1, new(0, 6, 0, 1)).FontWeight = FontWeights.SemiBold;
            Line(text, 12, .7, new(0, 0, 0, 2));
        }
        var done = Push(T("Got it", "متوجه شدم"), Close);
        done.HorizontalAlignment = HorizontalAlignment.Left; done.Margin = new(0, 14, 0, 0);
        list.Children.Add(done);

        FontFamily = fa ? Config.Vazir : new FontFamily("Segoe UI");
        Content = new Border { CornerRadius = new(22), Padding = new(24), Child = list, BorderThickness = new(1),
            BorderBrush = new SolidColorBrush(Color.FromArgb(60, 255, 255, 255)),
            Background = new LinearGradientBrush(Color.FromRgb(46, 46, 52), Color.FromRgb(14, 14, 18), 45) };
    }
}
