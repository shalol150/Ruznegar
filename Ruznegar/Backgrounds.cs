using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Ruznegar;

public sealed partial class MainWindow
{
    sealed record Palette(string Id, string Name, uint Dark, uint Light,
        uint Sky = 0, uint Pool = 0, uint Edge = 0);

    static readonly Palette[] Backgrounds =
    [
        new("default", "Default", 0x081324, 0xDCEBFA, 0x91BEFF, 0x22CDBF, 0x9664FF),
        new("ocean", "Ocean", 0x031E3B, 0xCBEAFF, 0x08BCE6, 0x2778FF, 0x13DECD),
        new("iris", "Iris", 0x1D0D38, 0xEADFFF, 0xB965FF, 0x5360FF, 0xF779DE),
        new("berry", "Berry", 0x330D28, 0xFFE0EE, 0xFE629D, 0xAD41BF, 0xFF8879),
        new("sunset", "Sunset", 0x321727, 0xFFE3D5, 0xFF9645, 0xEF4B62, 0xA86BE8),
        new("honey", "Honey", 0x281C0C, 0xFFEFD3, 0xFFCA5C, 0xEF642D, 0xEB9C32),
        new("fern", "Fern", 0x07251F, 0xDDF4E2, 0x9CCB4A, 0x01BCA9, 0x55D879),
        new("lagoon", "Lagoon", 0x03232C, 0xD0F5F2, 0x04D3AB, 0x216DA9, 0x32C7EA),
        new("slate", "Slate", 0x20232A, 0xE2E5EA),
        new("denim", "Denim", 0x142E52, 0xC9DDF7),
        new("plum", "Plum", 0x382043, 0xEAD4F2),
        new("sage", "Sage", 0x1D3731, 0xD1E6D9)
    ];

    void PaintBackground(string preset, string photo)
    {
        var palette = Backgrounds.FirstOrDefault(p => p.Id == preset) ?? Backgrounds[0];
        bool original = palette == Backgrounds[0];
        uint baseColor = Light ? palette.Light : palette.Dark;
        Root.Background = original ? Ink(baseColor, Light ? (byte)225 : (byte)218) : Ink(baseColor);
        var sky = original ? Accent.Color : Ink(palette.Sky).Color;
        byte intensity = Light ? (byte)105 : (byte)119;
        bool solid = palette.Sky == 0;
        SkyLight.Background = solid ? null : Glow(.05, -.08, .68,
            Alpha(sky, original ? (Light ? (byte)78 : (byte)105) : intensity));
        PoolLight.Background = solid ? null : Glow(.58, 1.12, .62,
            Ink(palette.Pool, original ? (Light ? (byte)80 : (byte)73) : intensity).Color);
        EdgeLight.Background = solid ? null : Glow(1, .2, .48,
            Ink(palette.Edge, original ? (Light ? (byte)82 : (byte)92) : intensity).Color);
        Wallpaper.Source = preset == "" ? Picture(photo) : null;
        CalendarPane.Background = Frost(original ? null : baseColor);
        Inspector.Background = Frost(original ? null : baseColor);
    }

    async void Settings(object sender, RoutedEventArgs args)
    {
        var options = vm.Options;
        string photo = options.Wallpaper;
        string preset = options.BackgroundPreset;
        if (preset == "" && photo == "" || preset != "" && !Backgrounds.Any(p => p.Id == preset))
            preset = Backgrounds[0].Id;

        var panel = new StackPanel { Spacing = 14, Width = 408 };
        var theme = new ComboBox { Header = "Theme", ItemsSource = new[] { "Dark", "Light" },
            SelectedIndex = Light ? 1 : 0, Width = 198 };
        var accent = new ComboBox { Header = "Accent color", ItemsSource = Accents,
            SelectedIndex = options.Accent, Width = 198 };
        var row = Row(12);
        row.Children.Add(theme);
        row.Children.Add(accent);
        panel.Children.Add(row);
        var holidayColor = new ComboBox { Header = "Iran holiday color", Width = 198,
            ItemsSource = new[] { "Rose", "Amber", "Teal", "Violet", "Blue" },
            SelectedIndex = Math.Clamp(options.HolidayColor, 0, 4) };
        var dateKey = vm.Selected.Global("yyyy-MM-dd");
        var extras = options.ExtraHolidays.Split(',', StringSplitOptions.RemoveEmptyEntries).ToHashSet();
        var extra = new CheckBox { Content = "Extra holiday on\n" + PersianText(vm.Selected.Jalali()),
            IsChecked = extras.Contains(dateKey), VerticalAlignment = VerticalAlignment.Bottom };
        var holidays = Row(12);
        holidays.Children.Add(holidayColor);
        holidays.Children.Add(extra);
        panel.Children.Add(holidays);
        panel.Children.Add(Label("Background", 15, TextColor, true));

        var choices = new Grid { ColumnSpacing = 8, RowSpacing = 8 };
        Columns(choices, -1, -1, -1, -1);
        var swatches = new List<(Palette Palette, Button Button, Grid Preview, Border Check)>();
        var thumbnail = new Image { Width = 52, Height = 36, Stretch = Stretch.UniformToFill, Source = Picture(photo) };
        var photoLine = Row(10);
        photoLine.Children.Add(new Border { Child = thumbnail, CornerRadius = new(8), Background = Tile });
        photoLine.Children.Add(Label("My photo", 13, TextColor, true));
        var usePhoto = new Button { Style = (Style)Application.Current.Resources["Tool"], Content = photoLine };
        usePhoto.BorderThickness = new(2);
        usePhoto.Padding = new(4, 4, 12, 4);
        var files = Row(8);
        var remove = new Button { Style = (Style)Application.Current.Resources["Tool"], Content = Symbol("\uE711") };
        ToolTipService.SetToolTip(remove, "Remove photo");
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(remove, "Remove photo");
        usePhoto.Click += (_, _) => Select("");

        for (int i = 0; i < Backgrounds.Length; i++)
        {
            if (i % 4 == 0) choices.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var palette = Backgrounds[i];
            var sample = new Grid { Height = 62, CornerRadius = new(12) };
            var name = Label(palette.Name, 12, Ink(0xFFFFFF), true);
            name.Margin = new(9, 0, 0, 6);
            name.VerticalAlignment = VerticalAlignment.Bottom;
            var shade = Glass(Ink(0, 0).Color, Ink(0, 24).Color, Ink(0, 210).Color);
            shade.EndPoint = new(0, 1);
            sample.Children.Add(new Border { Background = shade, Child = name });
            var check = new Border { Background = Accent, Child = Symbol("\uE73E", 12, Contrast), CornerRadius = new(10),
                Width = 20, Height = 20, Margin = new(6), HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top };
            sample.Children.Add(check);
            var button = ActionButton(sample, palette.Name, () => Select(palette.Id));
            button.Padding = new(2);
            button.BorderThickness = new(2);
            button.CornerRadius = new(16);
            button.HorizontalAlignment = button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            Place(choices, button, i % 4, i / 4);
            swatches.Add((palette, button, sample, check));
        }
        panel.Children.Add(choices);

        var choose = ActionButton("Choose photo", "Choose a photo from this computer", async () =>
        {
            if (await Pick() is not string path) return;
            photo = path;
            thumbnail.Source = Picture(photo);
            Select("");
        });
        choose.Background = Tile;
        remove.Click += (_, _) =>
        {
            photo = "";
            thumbnail.Source = null;
            Select(preset == "" ? Backgrounds[0].Id : preset);
        };
        files.Children.Add(usePhoto);
        files.Children.Add(choose);
        files.Children.Add(remove);
        panel.Children.Add(files);

        void Select(string id)
        {
            preset = id;
            RefreshChoices();
            PaintBackground(preset, photo);
        }
        void RefreshChoices()
        {
            bool light = theme.SelectedIndex == 1;
            foreach (var (p, button, sample, check) in swatches)
            {
                var tint = Ink(light ? p.Light : p.Dark);
                sample.Background = p.Sky == 0 ? tint : Glass(Ink(p.Sky).Color, tint.Color, Ink(p.Edge).Color);
                bool selected = preset == p.Id;
                button.BorderBrush = selected ? Accent : Ink(0, 0);
                check.Visibility = Show(selected);
            }
            usePhoto.Visibility = remove.Visibility = Show(photo.Length != 0);
            usePhoto.BorderBrush = preset == "" ? Accent : Line;
        }
        theme.SelectionChanged += (_, _) => RefreshChoices();
        RefreshChoices();
        var dialog = Dialog("Settings", panel);
        AddUpdates(panel, dialog);
        var answer = await dialog.ShowAsync();
        if (exiting) return;
        if (answer != ContentDialogResult.Primary)
        {
            PaintBackground(options.BackgroundPreset, options.Wallpaper);
            return;
        }
        try
        {
            var updated = options.Copy();
            updated.HolidayColor = holidayColor.SelectedIndex;
            if (extra.IsChecked == true) extras.Add(dateKey); else extras.Remove(dateKey);
            updated.ExtraHolidays = string.Join(",", extras.Order());
            updated.Accent = accent.SelectedIndex;
            updated.Light = theme.SelectedIndex == 1;
            updated.Wallpaper = StorePhoto(photo);
            updated.BackgroundPreset = preset;
            vm.ChangeSettings(updated);
        }
        catch (Exception ex)
        {
            PaintBackground(options.BackgroundPreset, options.Wallpaper);
            Inform("Could not save settings. " + ex.Message);
        }
    }
}
