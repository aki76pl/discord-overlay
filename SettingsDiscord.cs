using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using static DiscordOverlay.L;

namespace DiscordOverlay;

public partial class SettingsWindow
{
    TextBlock _discordVoiceStatus = null!;

    static void OpenUrl(string url) => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });

    UIElement DiscordTab()
    {
        var p = Page();

        p.Children.Add(Header("Połączenie z Discordem"));
        p.Children.Add(Hint("Nakładka czyta Twój kanał głosowy i powiadomienia z aplikacji Discord na tym komputerze (lokalne RPC). " +
                            "Potrzebna jest Twoja własna, darmowa aplikacja w portalu Discord — jednorazowo ok. 3 minut."));
        _discordVoiceStatus = new TextBlock { FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = AccentB, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 8) };
        p.Children.Add(_discordVoiceStatus);

        var appId = Input(220);
        appId.Text = _cfg.DiscordAppId;
        p.Children.Add(Row(Label("Application ID", 120), appId, Btn("Zastosuj", () =>
        {
            var id = appId.Text.Trim();
            if (id != "" && !id.All(char.IsDigit)) { Info(T("Application ID to sam ciąg cyfr, np. 1234567890123456789.")); return; }
            _cfg.DiscordAppId = id;
            Changed();
        }), Btn("Otwórz portal Discord", () => OpenUrl("https://discord.com/developers/applications"))));

        var secret = new PasswordBox
        {
            Width = 260, Background = InputBg, Foreground = Fg, BorderBrush = Line, CaretBrush = Fg,
            Padding = new Thickness(4, 2, 4, 2), Margin = new Thickness(0, 0, 8, 0), VerticalContentAlignment = VerticalAlignment.Center,
        };
        if (_cfg.DiscordClientSecret != "") secret.Password = "••••••••";
        p.Children.Add(Row(Label("Client Secret", 120), secret, Btn("Zastosuj", () =>
        {
            var s = secret.Password.Trim();
            if (s == "••••••••") return;
            _cfg.DiscordClientSecret = DiscordVoice.Protect(s);
            secret.Password = s == "" ? "" : "••••••••";
            Changed();
        })));
        p.Children.Add(Row(
            Btn("Połącz z Discordem", () =>
            {
                if (_cfg.DiscordAppId == "" || _cfg.DiscordClientSecret == "") { Info(T("Najpierw podaj Application ID i Client Secret.")); return; }
                if (!_cfg.DiscordVoiceEnabled && !_cfg.DiscordMessagesEnabled) { _cfg.DiscordVoiceEnabled = true; _cfg.Save(); }
                _app.DiscordVc.Authorize();
            }, primary: true),
            Btn("Rozłącz i zapomnij dostęp", () => { _app.DiscordVc.Forget(); })));

        p.Children.Add(Header("Jak skonfigurować (jednorazowo)"));
        p.Children.Add(Hint("1. Kliknij „Otwórz portal Discord”, zaloguj się i wybierz „New Application” (nazwa dowolna, np. „Discord Overlay”).\n" +
                            "2. W „General Information” skopiuj Application ID, wklej powyżej i kliknij „Zastosuj”.\n" +
                            "3. W zakładce OAuth2 kliknij „Reset Secret”, skopiuj Client Secret do pola powyżej i kliknij „Zastosuj”.\n" +
                            "4. W OAuth2 → Redirects dodaj adres http://localhost i zapisz zmiany (Save Changes).\n" +
                            "5. Kliknij „Połącz z Discordem” i zatwierdź dostęp w oknie, które pokaże Discord.\n" +
                            "Później program łączy się sam przy każdym starcie, bez pytania."));
        p.Children.Add(Hint("Ograniczenie Discorda: te dane dostaje tylko właściciel aplikacji i osoby dodane w App Testers. " +
                            "Znajomi zakładają własną aplikację albo dodajesz ich jako testerów w portalu. " +
                            "Sekret i dostęp są zapisane zaszyfrowane, tylko dla Twojego konta Windows."));

        p.Children.Add(Header("Co pokazywać"));
        p.Children.Add(Check("Pokazuj mój kanał głosowy w nakładce", () => _cfg.DiscordVoiceEnabled, v => _cfg.DiscordVoiceEnabled = v));
        p.Children.Add(Check("Powiadamiaj, gdy ktoś wchodzi / wychodzi z mojego kanału", () => _cfg.DiscordVoiceJoinNotices, v => _cfg.DiscordVoiceJoinNotices = v));
        p.Children.Add(Check("Pokazuj wiadomości z Discorda w nakładce", () => _cfg.DiscordMessagesEnabled, v => _cfg.DiscordMessagesEnabled = v));
        p.Children.Add(Check("Pobieraj awatary z Discorda (gdy ulubiony nie ma własnego)", () => _cfg.DiscordAvatars, v => _cfg.DiscordAvatars = v));
        p.Children.Add(Hint("Wiadomości: te same, o których Discord powiadamia na pulpicie (prywatne, wzmianki, kanały z włączonymi powiadomieniami). Discord nie wysyła ich, gdy jego okno jest aktywne."));
        p.Children.Add(Hint("Nie jest powiązany z Discord Inc. Discord jest znakiem towarowym Discord Inc."));
        return Scroll(p);
    }

    void DiscordTimerTick()
    {
        if (_discordVoiceStatus != null)
            _discordVoiceStatus.Text = "● " + (!_cfg.DiscordVoiceEnabled && !_cfg.DiscordMessagesEnabled ? T("Wyłączone.") : _app.DiscordVc.Status is { Length: > 0 } s ? s : T("Łączenie…"));
    }
}
