using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace Ruznegar;

public sealed partial class MainWindow
{
    (bool Light, int Accent, string Wallpaper, string Preset)? appearance;
    Brush CellFill = null!, CellRim = null!, SelectedFill = null!, HolidayFill = null!;

    static Color Alpha(Color color, byte opacity) => Color.FromArgb(opacity, color.R, color.G, color.B);

    static LinearGradientBrush Glass(Color top, Color middle, Color bottom) => new()
    {
        StartPoint = new(0, 0), EndPoint = new(.7, 1),
        GradientStops =
        {
            new GradientStop { Color = top },
            new GradientStop { Color = middle, Offset = .46 },
            new GradientStop { Color = bottom, Offset = 1 }
        }
    };

    static RadialGradientBrush Glow(double x, double y, double radius, Color color) => new()
    {
        Center = new(x, y), GradientOrigin = new(x, y), RadiusX = radius, RadiusY = radius * 1.25,
        GradientStops =
        {
            new GradientStop { Color = color },
            new GradientStop { Color = Alpha(color, 0), Offset = 1 }
        }
    };

    AcrylicBrush Frost(uint? baseColor = null) => new()
    {
        TintColor = baseColor is uint tint ? Ink(tint).Color : Tone(0x101D35, 0xF5FAFF).Color,
        TintOpacity = Light ? .41 : .32,
        TintLuminosityOpacity = .28,
        FallbackColor = baseColor is uint fallback ? Ink(fallback).Color : Tone(0x1B2A42, 0xE7F1FB).Color
    };

    void ApplyGlass()
    {
        var key = (Light, vm.Options.Accent, vm.Options.Wallpaper, vm.Options.BackgroundPreset);
        if (appearance == key) return;
        appearance = key;
        Color White(byte dark, byte light) => Ink(0xFFFFFF, Light ? light : dark).Color;
        Color Hue(byte dark, byte light) => Alpha(Accent.Color, Light ? light : dark);
        var rim = Glass(White(112, 250), White(27, 105), White(62, 200));
        var shine = Glass(White(24, 76), White(1, 10), White(9, 36));
        var control = Glass(White(32, 180), White(12, 88), White(19, 130));
        PaintBackground(vm.Options.BackgroundPreset, vm.Options.Wallpaper);
        CalendarPane.BorderBrush = Inspector.BorderBrush = rim;
        CalendarShine.Background = InspectorShine.Background = shine;
        Tabs.Background = Navigation.Background = Light ? Ink(0x38557A, 19) : Ink(0x030C21, 60);
        Today.Background = Mode.Background = Search.Background = control;
        Tabs.BorderBrush = Navigation.BorderBrush = Mode.BorderBrush = Today.BorderBrush = Search.BorderBrush = rim;
        Divider.Background = Line;
        CellFill = Glass(White(20, 98), White(7, 48), White(11, 72));
        CellRim = Glass(White(38, 172), White(10, 52), White(18, 110));
        var warm = HolidayInk.Color;
        HolidayFill = Glass(Alpha(warm, Light ? (byte)94 : (byte)22), White(5, 65), White(12, 95));
        SelectedFill = Glass(Hue(76, 52), Hue(33, 17), Hue(58, 32));
        EmptyOrb.Background = SelectedFill;
        EmptyOrb.BorderBrush = Customize.BorderBrush = rim;
        EmptyIcon.Foreground = Accent;
        EmptyLabel.Foreground = Muted;
        AddPlan.Background = Glass(Light ? Hue(255, 228) : White(228, 255), Accent.Color, Hue(210, 242));
        AddPlan.Foreground = Contrast;
        AddPlan.BorderBrush = DeletePlans.BorderBrush = CopyPlans.BorderBrush = PastePlans.BorderBrush = rim;
        DeletePlans.Background = CopyPlans.Background = PastePlans.Background = control;
        DeletePlans.Foreground = Muted;
        CopyPlans.Foreground = PastePlans.Foreground = Accent;
    }
}
