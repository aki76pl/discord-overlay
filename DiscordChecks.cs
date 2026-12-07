using System.IO;
using System.Text.Json.Nodes;
using System.Windows;

namespace DiscordOverlay;

/// <summary>Kontrole integracji z Discordem bez połączenia z Discordem (część --design-check).</summary>
public static class DiscordChecks
{
    public static void Run(string output)
    {
        CheckSecrets();
        CheckVoice(output);
        File.WriteAllText(Path.Combine(output, "discord-checks.txt"), "PASS");
    }

    static void Fail(string message) => throw new InvalidOperationException(message);

    static void CheckSecrets()
    {
        const string secret = "very-secret-value";
        var stored = DiscordVoice.Protect(secret);
        if (stored.Contains(secret) || !stored.StartsWith("dpapi:")) Fail("Client secret is not encrypted.");
        if (DiscordVoice.Unprotect(stored) != secret) Fail("Encrypted secret does not round-trip.");
        if (DiscordVoice.Unprotect("dpapi:broken") != "") Fail("Broken secret must read as empty.");
        if (DiscordVoice.Protect("") != "") Fail("Empty secret must stay empty.");
    }

    static void CheckVoice(string output)
    {
        var cfg = new Config { DiscordVoiceEnabled = true, DiscordVoiceJoinNotices = true, DiscordMessagesEnabled = true, DiscordAppId = "1" };
        cfg.IgnoredClients.Add(new Ignored { Uid = DiscordVoice.UidPrefix + "99" });
        var voice = new DiscordVoice(cfg);
        var notices = new List<Notice>();
        var talk = new List<(string Nick, bool Talking)>();
        voice.Notice += notices.Add;
        voice.TalkChanged += (c, on) => talk.Add((c.Nickname, on));
        if (voice.View() != null) Fail("No channel must mean no Discord section.");

        JsonObject State(string id, string name, bool selfMute = false) => new()
        {
            ["nick"] = name,
            ["user"] = new JsonObject { ["id"] = id, ["username"] = name.ToLowerInvariant(), ["avatar"] = "0123456789abcdef0123456789abcdef" },
            ["voice_state"] = new JsonObject { ["self_mute"] = selfMute, ["self_deaf"] = false },
        };
        voice.TestSetChannel("10", new JsonObject
        {
            ["id"] = "500", ["name"] = "Ogólny",
            ["voice_states"] = new JsonArray(State("10", "Ja", selfMute: true), State("20", "Kuba"), State("99", "Bot")),
        }, "Klan");
        var view = voice.View() ?? throw new InvalidOperationException("Discord section missing.");
        if (view.ConnectionId != DiscordVoice.ConnectionId || view.Channel != "Ogólny" || view.Server != "Discord · Klan")
            Fail("Discord section header is wrong.");
        if (view.Members.Count != 2 || !view.MyInputMuted) Fail("Discord members, ignore list or own mute state are wrong.");
        if (view.Members.Any(m => m.Avatar != "0123456789abcdef0123456789abcdef")) Fail("Discord avatar hash is not kept.");
        if (voice.Others().Count != 2 || voice.Others().Any(m => m.Nickname == "Ja")) Fail("Others() must list everyone but me, ignored included.");

        voice.TestEvent("SPEAKING_START", new JsonObject { ["user_id"] = "20", ["channel_id"] = "500" });
        if (voice.View()!.Members.Single(m => m.Nickname == "Kuba").Talking != true) Fail("Speaking start not applied.");
        voice.TestEvent("SPEAKING_STOP", new JsonObject { ["user_id"] = "20" });
        if (voice.View()!.Members.Single(m => m.Nickname == "Kuba").Talking) Fail("Speaking stop not applied.");
        if (!talk.SequenceEqual(new[] { ("Kuba", true), ("Kuba", false) })) Fail("Talk statistics events are wrong.");
        voice.TestEvent("SPEAKING_START", new JsonObject { ["user_id"] = "99" });
        if (talk.Count != 2) Fail("Ignored speaker must not count in statistics.");

        voice.TestEvent("VOICE_STATE_CREATE", State("30", "Ola"));
        if (voice.View()!.Members.Count != 3 || notices.LastOrDefault()?.Kind != NoticeKind.Join || !notices[^1].Text.StartsWith("Ola ") || notices[^1].Who?.Uid != DiscordVoice.UidPrefix + "30")
            Fail("Discord join not applied or not announced.");
        voice.TestEvent("VOICE_STATE_UPDATE", State("30", "Ola", selfMute: true));
        if (!voice.View()!.Members.Single(m => m.Nickname == "Ola").InputMuted) Fail("Discord mute update not applied.");
        voice.TestEvent("VOICE_STATE_DELETE", State("30", "Ola"));
        if (voice.View()!.Members.Count != 2 || notices[^1].Kind != NoticeKind.Leave) Fail("Discord leave not applied or not announced.");
        int before = notices.Count;
        voice.TestEvent("VOICE_STATE_CREATE", State("99", "Bot"));
        if (notices.Count != before) Fail("Ignored Discord user must not be announced.");

        voice.TestEvent("NOTIFICATION_CREATE", new JsonObject
        {
            ["title"] = "Kuba", ["body"] = "idziemy?",
            ["message"] = new JsonObject { ["content"] = "idziemy?", ["author"] = new JsonObject { ["id"] = "20", ["username"] = "kuba" } },
        });
        if (notices[^1].Kind != NoticeKind.Message || !notices[^1].Text.Contains("Kuba: idziemy?")) Fail("Discord message not shown.");

        // Nakładka: kanał Discorda jest rysowany pod nagłówkiem „serwer · kanał”.
        var ocfg = new Config { ShowChannelList = true };
        var idle = new OverlayState(new List<ServerView>(), "Discord: nie jesteś na kanale głosowym");
        double Height(OverlayState s)
        {
            var v = new OverlayView(ocfg, preview: true);
            v.ApplyTheme(Theme.ByName("Aurora"));
            v.Render(s);
            v.Measure(new Size(600, 2000)); v.Arrange(new Rect(v.DesiredSize)); v.UpdateLayout();
            return v.ActualHeight;
        }
        var alone = new OverlayState(new List<ServerView> { voice.View()! });
        if (Height(alone) <= Height(idle) || Height(idle) <= 0) Fail("Discord channel or idle text is not rendered.");

        cfg.DiscordVoiceEnabled = false;
        if (voice.View() != null) Fail("Disabled voice channel must hide the Discord section.");
        cfg.DiscordVoiceEnabled = true;
        voice.TestEvent("SPEAKING_START", new JsonObject { ["user_id"] = "20" });
        voice.TestSetChannel("10", new JsonObject { ["id"] = "501", ["name"] = "AFK" }, "");
        if (talk[^1] != ("Kuba", false)) Fail("Leaving a channel must end talk time of speakers.");
    }
}
