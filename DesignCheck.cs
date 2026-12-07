using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DiscordOverlay;

// Opt-in rendering check for release validation; never used during normal startup.
internal static class DesignCheck
{
    internal static void Run(App app)
    {
        string output = Path.Combine(Config.Dir, "design-check");
        Directory.CreateDirectory(output);
        try
        {
            var settings = new SettingsWindow(app);
            settings.Show();
            for (int i = 0; i < 11; i++)
            {
                settings.SelectTab(i);
                settings.UpdateLayout();
                Save(settings, Path.Combine(output, $"settings-{i}.png"));
            }
            var overlay = new OverlayView(app.Cfg, preview: true);
            overlay.ApplyTheme(Theme.ByName("Aurora")); overlay.ShowDemo();
            overlay.Measure(new Size(600, 1000));
            overlay.Arrange(new Rect(overlay.DesiredSize)); overlay.UpdateLayout();
            Save(overlay, Path.Combine(output, "overlay.png"));
            int previousSpacing = app.Cfg.UserSpacing;
            double previousHeight = 0;
            foreach (int spacing in new[] { 0, 2, 20 })
            {
                app.Cfg.UserSpacing = spacing;
                overlay = new OverlayView(app.Cfg, preview: true);
                overlay.ApplyTheme(Theme.ByName("Aurora"));
                overlay.ShowDemo();
                overlay.Measure(new Size(600, 1000));
                overlay.Arrange(new Rect(overlay.DesiredSize)); overlay.UpdateLayout();
                if (overlay.ActualHeight <= previousHeight) throw new InvalidOperationException("Participant spacing did not increase overlay height.");
                previousHeight = overlay.ActualHeight;
                Save(overlay, Path.Combine(output, $"overlay-spacing-{spacing}.png"));
            }
            app.Cfg.UserSpacing = previousSpacing;
            var oldConfig = System.Text.Json.JsonSerializer.Deserialize<Config>("{}");
            if (oldConfig?.UserSpacing != 2) throw new InvalidOperationException("Missing spacing must default to 2.");
            var roundTrip = System.Text.Json.JsonSerializer.Deserialize<Config>(System.Text.Json.JsonSerializer.Serialize(new Config { UserSpacing = 12 }));
            if (roundTrip?.UserSpacing != 12) throw new InvalidOperationException("Spacing must survive configuration serialization.");
            CheckSpeakerTransitions();
            CheckNewFeatures(output);
            UpdateHandoverChecks.Run(output);
            NotificationSoundChecks.Run(output);
            InstallerChecks.Run(output);
            DiscordChecks.Run(output);
            var cfg = new Config { MinimalMode = true, ShowChannelList = true };
            double verticalWidth = 0, verticalHeight = 0;
            foreach (bool horizontal in new[] { false, true })
            {
                cfg.HorizontalLayout = horizontal;
                var view = new OverlayView(cfg, preview: true);
                view.ApplyTheme(Theme.ByName("Aurora")); view.ShowDemo();
                view.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                view.Arrange(new Rect(view.DesiredSize)); view.UpdateLayout();
                if (!horizontal) { verticalWidth = view.ActualWidth; verticalHeight = view.ActualHeight; }
                else if (view.ActualWidth <= verticalWidth || view.ActualHeight >= verticalHeight)
                    throw new InvalidOperationException("Horizontal minimal layout must be wider and shorter.");
                Save(view, Path.Combine(output, $"minimal-{horizontal}.png"));
            }
            var profile = new GameProfile { Game = "test", MinimalMode = true, HorizontalLayout = true, Scale = 1.3 };
            cfg.Profiles.Add(profile);
            cfg.Favorites.Add(new Favorite { Uid = "unique-user", Alias = "Pilot", Color = "#FF00FF00" });
            var restored = System.Text.Json.JsonSerializer.Deserialize<Config>(System.Text.Json.JsonSerializer.Serialize(cfg))!;
            if (restored.Profiles[0].HorizontalLayout != true || restored.FavoriteFor("unique-user")?.Alias != "Pilot" || restored.Profiles[0].Scale != 1.3)
                throw new InvalidOperationException("Profiles and aliases must survive configuration serialization.");
            settings.Close();
            File.WriteAllText(Path.Combine(output, "result.txt"), "PASS: 11 settings sections; Discord encrypted secret, voice channel members/avatars/speaking/talk statistics/joins/leaves/ignore/messages/idle text/overlay header; spacing; speaker hold/fade/resume/disconnect/identity; minimal layouts; saved profiles and aliases; voice indicator motion/lifecycle; equalizer bars (own mic level, other speakers, cleanup); avatar import/fallback; appearance preset roundtrip/privacy; updater locked legacy backup, target lock, transient lock, launch rollback, parent exit and settings preservation; notification PCM audio, output selection, error reporting, Discord join/leave/message sounds and saved sound preferences; first install, locked/readonly target, self-copy guard, installation rollback and staging.");
        }
        catch (Exception ex)
        {
            File.WriteAllText(Path.Combine(output, "result.txt"), ex.ToString());
            Environment.ExitCode = 1;
        }
        finally { app.Shutdown(); }
    }

    static void CheckNewFeatures(string output)
    {
        foreach (string style in new[] { "Pulse", "Bars", "Static" })
        foreach (bool talking in new[] { false, true })
        foreach (bool motion in new[] { false, true })
        {
            var indicator = (System.Windows.Controls.Grid)VoiceIndicator.Create(style, talking, false, false, Brushes.Cyan, motion);
            indicator.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
            bool animated = indicator.Children.OfType<System.Windows.Shapes.Shape>().Any(shape => shape.HasAnimatedProperties || shape.RenderTransform.HasAnimatedProperties);
            if (animated != (talking && motion && style != "Static")) throw new InvalidOperationException("Voice indicator animation state is incorrect.");
            indicator.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));
            if (indicator.Children.OfType<System.Windows.Shapes.Shape>().Any(shape => shape.HasAnimatedProperties || shape.RenderTransform.HasAnimatedProperties))
                throw new InvalidOperationException("Voice animations must be removed on unload.");
        }
        var source = new System.Windows.Controls.Border { Width = 80, Height = 40, Background = Brushes.Red };
        source.Measure(new Size(80, 40)); source.Arrange(new Rect(0, 0, 80, 40));
        string input = Path.Combine(output, "avatar-input.png"); Save(source, input);
        var favourite = new Favorite { Uid = "test-user", AvatarPng = AvatarStore.Import(input) };
        var image = AvatarStore.ImageFor(favourite);
        if (image?.PixelWidth != 64 || image.PixelHeight != 64 || AvatarStore.Initials("Jan Kowalski") != "JK")
            throw new InvalidOperationException("Avatar size or initials are incorrect.");
        favourite.AvatarPng = "broken-image";
        if (AvatarStore.ImageFor(favourite) != null) throw new InvalidOperationException("Broken avatar must fall back to initials.");
        CheckEqualizer();
        foreach (string style in new[] { "Equalizer", "Pulse", "Bars", "Static" })
        {
            var cfg = new Config { VoiceIndicatorStyle = style, ShowAvatars = true };
            var view = new OverlayView(cfg, preview: true); view.ApplyTheme(Theme.ByName("Aurora")); view.ShowDemo();
            view.Measure(new Size(900, 1000)); view.Arrange(new Rect(view.DesiredSize)); view.UpdateLayout();
            Save(view, Path.Combine(output, "voice-" + style + ".png"));
        }
        var config = new Config { DiscordClientSecret = "do-not-export-token", DiscordAppId = "12345", VoiceIndicatorStyle = "Bars", Scale = 1.4, SpeakerHoldSeconds = 4 };
        string presetFile = Path.Combine(output, "test.dolook"); AppearancePreset.Capture(config).Export(presetFile);
        if (File.ReadAllText(presetFile).Contains("do-not-export-token") || File.ReadAllText(presetFile).Contains("12345")) throw new InvalidOperationException("Appearance preset leaked Discord credentials.");
        var target = new Config { DiscordClientSecret = "keep-existing-token" };
        AppearancePreset.Read(presetFile).Apply(target);
        if (target.DiscordClientSecret != "keep-existing-token" || target.VoiceIndicatorStyle != "Bars" || target.Scale != 1.4 || target.SpeakerHoldSeconds != 4)
            throw new InvalidOperationException("Appearance preset failed to preserve settings.");
        File.WriteAllText(presetFile, "{\"FormatVersion\":99}");
        bool rejected = false; try { AppearancePreset.Read(presetFile); } catch (InvalidDataException) { rejected = true; }
        if (!rejected) throw new InvalidOperationException("Unknown appearance format must be rejected.");
    }

    /// <summary>Korektor: aktywny tylko przy mówieniu z animacjami, Twój według poziomu mikrofonu, sprzątany po usunięciu.</summary>
    static void CheckEqualizer()
    {
        var old = VoiceIndicator.MyLevel;
        try
        {
            int before = VoiceIndicator.LiveCount;
            var idle = (System.Windows.Controls.Panel)VoiceIndicator.Create("Equalizer", false, false, false, Brushes.Cyan, true);
            idle.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
            var still = (System.Windows.Controls.Panel)VoiceIndicator.Create("Equalizer", true, false, false, Brushes.Cyan, false);
            still.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
            if (VoiceIndicator.LiveCount != before) throw new InvalidOperationException("Silent or motion-off equalizer must not animate.");
            if (idle.Children.Count != 4) throw new InvalidOperationException("Equalizer must have 4 bars.");

            double Heights(System.Windows.Controls.Panel p) => p.Children.OfType<System.Windows.Shapes.Rectangle>().Sum(r => ((ScaleTransform)r.RenderTransform).ScaleY);
            float level = 0;
            VoiceIndicator.MyLevel = () => level;
            var me = (System.Windows.Controls.Panel)VoiceIndicator.Create("Equalizer", true, false, false, Brushes.Cyan, true, me: true);
            me.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
            var other = (System.Windows.Controls.Panel)VoiceIndicator.Create("Equalizer", true, false, false, Brushes.Cyan, true);
            other.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
            if (VoiceIndicator.LiveCount != before + 2) throw new InvalidOperationException("Talking equalizers must be live.");
            for (int i = 0; i < 20; i++) VoiceIndicator.Step();
            double quiet = Heights(me);
            var otherShape = string.Join(",", other.Children.OfType<System.Windows.Shapes.Rectangle>().Select(r => ((ScaleTransform)r.RenderTransform).ScaleY.ToString("0.00")));
            level = 0.9f;
            for (int i = 0; i < 20; i++) VoiceIndicator.Step();
            if (Heights(me) <= quiet + 0.5) throw new InvalidOperationException("Own equalizer must follow microphone level.");
            if (otherShape == string.Join(",", other.Children.OfType<System.Windows.Shapes.Rectangle>().Select(r => ((ScaleTransform)r.RenderTransform).ScaleY.ToString("0.00"))))
                throw new InvalidOperationException("Equalizer bars of other speakers must move.");
            me.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));
            other.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent));
            if (VoiceIndicator.LiveCount != before) throw new InvalidOperationException("Equalizers must stop on unload.");
        }
        finally { VoiceIndicator.MyLevel = old; }
    }

    static void CheckSpeakerTransitions()
    {
        var cfg = new Config { ShowChannelList = false, SpeakerHoldSeconds = 2, SpeakerFadeMilliseconds = 500 };
        var state = OverlayView.DemoState(cfg);
        var member = state.Servers[0].Members[0];
        var history = new SpeakerVisibility();
        void Expect(double value, long time)
        {
            if (Math.Abs(history.Opacity(1, member, cfg, time) - value) > .001)
                throw new InvalidOperationException($"Unexpected speaker opacity at {time}.");
        }
        history.Observe(state, 0); Expect(1, 0);
        member.Talking = false; history.Observe(state, 100);
        Expect(1, 2100); Expect(.5, 2350); Expect(0, 2600);
        member.Talking = true; history.Observe(state, 2400); Expect(1, 2400);
        member.Talking = false; history.Observe(state, 2500); Expect(1, 2500);
        cfg.SpeakerFade = false; Expect(0, 2501);
        cfg.ShowChannelList = true; Expect(1, 2600);
        cfg.ShowChannelList = false; cfg.SpeakerFade = true;
        history.Observe(OverlayState.Disconnected, 2600); Expect(0, 2601);
        member.Talking = true; history.Observe(state, 2700);
        member.Talking = false; member.Uid = "replacement-user"; history.Observe(state, 2800); Expect(0, 2800);
    }

    static void Save(FrameworkElement element, string path)
    {
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(element.ActualWidth), (int)Math.Ceiling(element.ActualHeight), 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(element);
        var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(path); encoder.Save(file);
    }
}
