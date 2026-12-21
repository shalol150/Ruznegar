using System.Runtime.InteropServices;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Ruznegar;

public sealed partial class MainWindow
{
    Grid ReminderCard(Window popup, string text, string detail, DateTime date)
    {
        var foreground = Tone(0xFFFFFF, 0x0C1524);
        var secondary = Tone(0xEFF5FF, 0x182338);
        var glass = Light
            ? Glass(Ink(0xFFFFFF, 186).Color, Ink(0xEFF6FF, 154).Color, Ink(0xE2EAFB, 170).Color)
            : Glass(Ink(0x354158, 158).Color, Ink(0x101827, 166).Color, Ink(0x192338, 146).Color);
        // WinUI's light root paints a white backing. Keep the composition surface dark
        // and apply the chosen theme to the glass colors and inner controls.
        var card = new Grid { RequestedTheme = ElementTheme.Dark, CornerRadius = new(26),
            Background = glass };
        // A broad reflection inside the glass, without an outline.
        card.Children.Add(new Border { Background = Glow(.14, -.18, .66, Ink(0xFFFFFF, 54).Color),
            IsHitTestVisible = false });
        card.Children.Add(new Border { Background = Glow(1, 1, .52, Alpha(Accent.Color, 28)),
            IsHitTestVisible = false });

        var body = new Grid { RequestedTheme = Root.RequestedTheme, Margin = new(16, 11, 13, 12), ColumnSpacing = 13 };
        Columns(body, 44, -1);
        Place(body, new Image { Source = Logo.Source, Width = 44, Height = 44,
            VerticalAlignment = VerticalAlignment.Center, Stretch = Stretch.Uniform });
        var content = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition { Height = new GridLength(28) }, new RowDefinition(),
                new RowDefinition { Height = new GridLength(30) }
            }
        };
        Place(body, content, 1);
        card.Children.Add(body);

        var capsule = Light ? Ink(0xFFFFFF, 115) : Ink(0xFFFFFF, 36);
        var header = new Grid();
        Columns(header, -1, 0);
        Place(header, Label("Ruznegar", 13, secondary, true));
        var dismiss = ActionButton(Symbol("\uE711", 11, foreground), "Dismiss", popup.Close);
        dismiss.Width = dismiss.Height = dismiss.MinHeight = dismiss.MinWidth = 27;
        dismiss.Padding = new(0);
        dismiss.Background = capsule;
        Place(header, dismiss, 1);
        Place(content, header);

        var title = Label(text, 17, foreground, true);
        title.TextWrapping = TextWrapping.Wrap;
        title.MaxLines = 2;
        Place(content, title, 0, 1);
        var footer = new Grid { ColumnSpacing = 6 };
        Columns(footer, -1, 0);
        Place(footer, Label(detail, 13, secondary));
        var open = ActionButton(Label("Open calendar", 12, foreground, true), "Open calendar", () =>
        {
            popup.Close();
            OpenReminder(date);
        });
        open.MinHeight = open.Height = 30;
        open.Padding = new(12, 0, 12, 0);
        open.Background = capsule;
        Place(footer, open, 1);
        Place(content, footer, 0, 2);
        return card;
    }
}

// Keep the window transparent and render only the translucent card and its opaque contents.
// Applying opacity to the HWND would fade the text and icons as well.
internal sealed partial class ReminderBackdrop(nint hwnd) : SystemBackdrop
{
    static readonly Lazy<Windows.UI.Composition.Compositor> desktop = new(() => new());

    protected override void OnTargetConnected(ICompositionSupportsSystemBackdrop target, XamlRoot root)
    {
        base.OnTargetConnected(target, root);
        target.SystemBackdrop = desktop.Value.CreateColorBrush(Microsoft.UI.Colors.Transparent);
        HideFrame(hwnd);
        // Enable desktop alpha composition without frosting the entire desktop behind the card.
        var region = CreateRectRgn(0, 0, 0, 0);
        try
        {
            var blur = new BlurBehind { Flags = 3, Enable = 1, Region = region };
            DwmEnableBlurBehindWindow(hwnd, ref blur);
        }
        finally { if (region != 0) DeleteObject(region); }
    }

    internal static void HideFrame(nint handle)
    {
        if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000)) return;
        const int borderColor = 34;
        uint noBorder = 0xFFFFFFFE;
        DwmSetWindowAttribute(handle, borderColor, ref noBorder, sizeof(uint));
    }

    internal static void RemoveNonClientFrame(nint handle)
    {
        const int style = -16, extendedStyle = -20;
        const uint caption = 0x00C00000, sizingFrame = 0x00040000, popup = 0x80000000;
        const uint dialogFrame = 0x1, windowEdge = 0x100, clientEdge = 0x200, staticEdge = 0x20000;
        uint flags = GetWindowLong(handle, style);
        uint extra = GetWindowLong(handle, extendedStyle);
        SetWindowLong(handle, style, (flags & ~(caption | sizingFrame)) | popup);
        SetWindowLong(handle, extendedStyle, extra & ~(dialogFrame | windowEdge | clientEdge | staticEdge));
        // Recalculate the client rectangle without moving, resizing or activating the alert.
        SetWindowPos(handle, 0, 0, 0, 0, 0, 0x20 | 0x10 | 0x04 | 0x02 | 0x01);
    }

    protected override void OnTargetDisconnected(ICompositionSupportsSystemBackdrop target)
    {
        var brush = target.SystemBackdrop;
        target.SystemBackdrop = null;
        brush?.Dispose();
        base.OnTargetDisconnected(target);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct BlurBehind
    {
        public uint Flags;
        public int Enable;
        public nint Region;
        public int Transition;
    }

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(nint window, int attribute, ref uint value, int size);
    [DllImport("dwmapi.dll")] static extern int DwmEnableBlurBehindWindow(nint window, ref BlurBehind settings);
    [DllImport("gdi32.dll")] static extern nint CreateRectRgn(int left, int top, int right, int bottom);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(nint handle);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] static extern uint GetWindowLong(nint handle, int index);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongW")] static extern uint SetWindowLong(nint handle, int index, uint value);
    [DllImport("user32.dll")] static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int w, int h, uint flags);
}
