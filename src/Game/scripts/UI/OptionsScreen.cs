using Emberfold.Game.Audio;
using Godot;

namespace Emberfold.Game.UI;

/// <summary>
/// Options (task 7.4): graphics quality, full screen and vertical sync;
/// volume of each sound group; and the keys of every action. Changes apply at
/// once and are saved when the screen closes.
/// </summary>
public static class OptionsScreen
{
    /// <param name="reopen">Shows this screen again (after the language changes, so it is redrawn in it).</param>
    public static Control Create(Action back, Action reopen, bool fromGame = true)
    {
        GameSettings settings = GameSettings.Current;
        Control root = Ui.ScreenRoot("Options");
        root.MouseFilter = Control.MouseFilterEnum.Stop;
        if (!fromGame)
        {
            root.AddChild(MainMenuScreen.Backdrop()); // from the main menu there is no game behind it
        }

        var dim = new ColorRect { Color = new Color(0, 0, 0, 0.55f) };
        dim.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        root.AddChild(dim);

        var tabs = new TabContainer { CustomMinimumSize = new Vector2(560, 380) };
        tabs.AddChild(Graphics(root, settings, reopen));
        tabs.AddChild(Sound(settings));
        tabs.AddChild(Keys(root, settings));

        void Close()
        {
            settings.Save();
            back();
        }

        VBoxContainer content = Ui.VBox(12, Ui.Title(Texts.OptionsTitle), tabs, Ui.Footer(Ui.Button(Texts.OptionsDone, Close, 120)));
        root.AddChild(Ui.Centered(Ui.Window(content)));
        return root;
    }

    private static Control Graphics(Control root, GameSettings settings, Action reopen)
    {
        // Language (task 11.0): applied at once; the screen is drawn again in it.
        Language[] languages = [Language.Portuguese, Language.English];
        OptionButton language = Ui.Options([Texts.LanguageName(Language.Portuguese), Texts.LanguageName(Language.English)], (int)settings.Language);
        language.ItemSelected += index =>
        {
            settings.Language = languages[index];
            settings.Save();
            Lang.Use(settings.Language);
            reopen();
        };
        Label languageNote = Ui.Label(Texts.LanguageNote, GameTheme.SmallFontSize, GameTheme.TextDim);
        languageNote.AutowrapMode = TextServer.AutowrapMode.WordSmart;

        OptionButton quality = Ui.Options(Texts.QualityNames, (int)settings.Quality);
        quality.ItemSelected += index =>
        {
            settings.Quality = (GraphicsQuality)(int)index;
            settings.Apply(root.GetViewport());
        };
        var fullscreen = new CheckBox { Text = Texts.OptionsFullscreen, ButtonPressed = settings.Fullscreen };
        fullscreen.Toggled += on =>
        {
            settings.Fullscreen = on;
            settings.Apply(root.GetViewport());
        };
        var vsync = new CheckBox { Text = Texts.OptionsVSync, ButtonPressed = settings.VSync };
        vsync.Toggled += on =>
        {
            settings.VSync = on;
            settings.Apply(root.GetViewport());
        };

        OptionButton icons = Ui.Options(Texts.IconSizeNames, (int)settings.Icons);
        icons.ItemSelected += index => settings.Icons = (IconSize)(int)index;

        Label note = Ui.Label(Texts.QualityNote, GameTheme.SmallFontSize, GameTheme.TextDim);
        note.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        VBoxContainer page = Ui.VBox(8, Ui.Field(Texts.OptionsLanguage, language), languageNote, Ui.Spacer(4), Ui.Field(Texts.OptionsQuality, quality), note, Ui.Spacer(4), Ui.Field(Texts.OptionsIcons, icons), Ui.Spacer(4), fullscreen, vsync);
        page.Name = Texts.OptionsGraphicsTab;
        return Padded(page);
    }

    private static Control Sound(GameSettings settings)
    {
        VBoxContainer page = Ui.VBox(10);
        for (int i = 0; i < settings.Volumes.Length; i++)
        {
            int bus = i;
            var slider = new HSlider { MinValue = 0, MaxValue = 100, Step = 5, Value = settings.Volumes[bus] * 100, CustomMinimumSize = new Vector2(380, 24), SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
            Label value = Ui.Label($"{settings.Volumes[bus] * 100:F0}%", GameTheme.SmallFontSize, GameTheme.TextDim);
            slider.ValueChanged += v =>
            {
                settings.Volumes[bus] = (float)v / 100f;
                GameAudio.SetVolume((AudioBus)bus, settings.Volumes[bus]);
                value.Text = $"{v:F0}%";
            };
            slider.DragEnded += _ => GameAudio.Play(bus == (int)AudioBus.Ambience ? Audio.Sound.Notice : Audio.Sound.Click);
            page.AddChild(Ui.Field(Texts.BusName((AudioBus)bus), Ui.HBox(12, slider, value)));
        }

        page.Name = Texts.OptionsSoundTab;
        return Padded(page);
    }

    private static Control Keys(Control root, GameSettings settings)
    {
        var grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 16);
        grid.AddThemeConstantOverride("v_separation", 3);
        var buttons = new List<(string Action, Button Button)>();
        var capture = new KeyCapture();
        root.AddChild(capture);

        void RefreshAll()
        {
            foreach ((string action, Button button) in buttons)
            {
                button.Text = HelpPanel.KeysOf(action);
            }
        }

        foreach ((string action, string label) in Texts.ActionLabels)
        {
            Button button = Ui.Button(HelpPanel.KeysOf(action), () => { }, 190);
            button.Pressed += () =>
            {
                RefreshAll();
                button.Text = Texts.PressAKey;
                capture.Begin(key =>
                {
                    if (key is { } chosen)
                    {
                        settings.Bind(action, chosen);
                    }

                    RefreshAll();
                });
            };
            grid.AddChild(Ui.Label(label, GameTheme.SmallFontSize));
            grid.AddChild(button);
            buttons.Add((action, button));
        }

        Button reset = Ui.Button(Texts.ResetKeys, () =>
        {
            settings.ResetKeys();
            RefreshAll();
        });
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(520, 300), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        scroll.AddChild(grid);
        VBoxContainer page = Ui.VBox(10, Ui.Label(Texts.KeysNote, GameTheme.SmallFontSize, GameTheme.TextDim), scroll, reset);
        page.Name = Texts.OptionsKeysTab;
        return Padded(page);
    }

    private static MarginContainer Padded(Control page)
    {
        var margin = new MarginContainer { Name = page.Name };
        foreach (string side in (ReadOnlySpan<string>)["margin_left", "margin_right", "margin_top", "margin_bottom"])
        {
            margin.AddThemeConstantOverride(side, 4);
        }

        margin.AddChild(page);
        return margin;
    }
}

/// <summary>Waits for the next key press (Esc cancels) and hands it over.</summary>
public partial class KeyCapture : Node
{
    private Action<Key?>? _done;

    public void Begin(Action<Key?> done) => _done = done;

    public override void _Input(InputEvent @event)
    {
        if (_done is null || @event is not InputEventKey { Pressed: true, Echo: false } key)
        {
            return;
        }

        GetViewport().SetInputAsHandled();
        Action<Key?> done = _done;
        _done = null;
        Key code = key.PhysicalKeycode != Key.None ? key.PhysicalKeycode : key.Keycode;
        done(code == Key.Escape ? null : code);
    }
}
