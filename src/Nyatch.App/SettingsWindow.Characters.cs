using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Nyatch.Core;

namespace Nyatch.App;

// The Theme page: the switch, and the themes on this PC, which can be used or deleted. A theme comes
// from a .nyatch file (installed from disk, or opened from the browser's downloads) or from the theme
// editor; nothing is fetched from the internet.
internal sealed partial class SettingsWindow
{
    private readonly CharacterPacks _packs = new();
    private string _packNote = "";                         // what went wrong last, under the list
    private string _packConfirm = "";                      // the pack whose Delete was clicked once

    private void ShowCharacters()
    {
        Head(_page);
        var inUse = _settings.Get("Characters.Pack");
        if (_packs.IsInstalled(inUse)) Picture(CharacterSample);
        Sections(_page);

        var installed = _packs.Installed();

        // The theme editor: making a theme, or changing one, in a window of its own.
        var editor = MainButton("Theme editor");
        editor.Click += (_, _) => Nyatch.ThemeEditor.ThemeEditor.Open();
        var fromFile = GhostButton("Install from a file");
        fromFile.Margin = new Thickness(6, 0, 0, 0);
        fromFile.Click += (_, _) => InstallPackFromFile();
        SectionStrip("Themes", null, editor, fromFile);
        var rows = Rows();
        foreach (var pack in installed) PackRow(rows, pack, inUse);
        if (installed.Count == 0)
        {
            Row(rows, "No themes yet", "Install one from a .nyatch file, or make your own in the theme editor.", null, hover: false);
        }
        if (_packNote.Length > 0) Note(_packNote);
    }

    /// <summary>One pack: its cover, what it is, and what can be done with it here.</summary>
    private void PackRow(StackPanel rows, CharacterPack pack, string inUse)
    {
        var facts = new List<string>();
        if (pack.Author.Length > 0) facts.Add("By " + pack.Author);
        facts.Add(pack.Version);
        if (pack.Pictures > 0) facts.Add($"{pack.Pictures} pictures");
        var line = string.Join(" · ", facts);
        if (pack.Description.Length > 0) line = pack.Description + "\n" + line;

        var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        void Add(FrameworkElement control)
        {
            if (right.Children.Count > 0) control.Margin = new Thickness(8, 0, 0, 0);
            right.Children.Add(control);
        }
        if (_packConfirm == pack.Id)
        {
            Add(new TextBlock { Text = "Delete it from this PC?", FontSize = 13, Foreground = _soft, VerticalAlignment = VerticalAlignment.Center });
            var yes = GhostButton("Delete");
            yes.Foreground = _danger;
            yes.Click += (_, _) => DeletePack(pack.Id);
            Add(yes);
            var no = GhostButton("Keep");
            no.Click += (_, _) =>
            {
                _packConfirm = "";
                ShowPage(keepScroll: true);
            };
            Add(no);
        }
        else
        {
            if (pack.Id != inUse)
            {
                var use = GhostButton("Use");
                use.Click += (_, _) => UsePack(pack.Id);
                Add(use);
            }
            var delete = GhostButton("Delete");
            delete.Click += (_, _) =>
            {
                _packConfirm = pack.Id;
                ShowPage(keepScroll: true);
            };
            Add(delete);
        }

        var row = Row(rows, pack.Name, line, right, hover: false);
        if (row.Child is not Grid grid || WordsOf(row) is not { } words) return;
        words.Margin = new Thickness(64, 0, 20, 0);
        if (words.Children[0] is TextBlock name)
        {
            // The name, the pack's colour beside it, and "In use".
            words.Children.RemoveAt(0);
            var title = new StackPanel { Orientation = Orientation.Horizontal };
            title.Children.Add(name);
            if (pack.AccentColour is { } colour)
            {
                var dot = new Border
                {
                    Width = 12, Height = 12, CornerRadius = new CornerRadius(6), Margin = new Thickness(8, 1, 0, 0), VerticalAlignment = VerticalAlignment.Center,
                    Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(colour)), BorderBrush = _line, BorderThickness = new Thickness(1),
                    ToolTip = $"Its colour: {colour}",
                };
                title.Children.Add(dot);
            }
            if (pack.Id == inUse) title.Children.Add(Chip("In use", _accent, _accentTint, margin: new Thickness(8, 1, 0, 0)));
            words.Children.Insert(0, title);
        }
        var cover = new Image { Width = 48, Height = 48, Stretch = Stretch.UniformToFill };
        RenderOptions.SetBitmapScalingMode(cover, BitmapScalingMode.HighQuality);
        var frame = new Border
        {
            Width = 48, Height = 48, CornerRadius = new CornerRadius(6), Background = _high, Child = cover,
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center,
            Clip = new RectangleGeometry(new Rect(0, 0, 48, 48), 6, 6),
        };
        grid.Children.Add(frame);
        cover.Source = LoadPicture(_packs.PreviewOf(pack.Id) ?? _packs.PictureOf(pack.Id, "idle", "happy"), 96);
    }

    private void InstallPackFromFile()
    {
        var pick = new Microsoft.Win32.OpenFileDialog { Title = "Install a theme", Filter = "Nyatch themes (*.nyatch)|*.nyatch" };
        if (pick.ShowDialog(this) != true) return;
        // What it is first, on its own colour; installed (and put to use) only when that says so.
        if (!PackInstallWindow.Ask(pick.FileName)) return;
        InstallPackFile(pick.FileName, use: true);
    }

    /// <summary>Install a .nyatch file and show it on the Characters page.</summary>
    internal void InstallPackFile(string file, bool use = false)
    {
        try
        {
            var pack = _packs.InstallFile(file);
            _packNote = "";
            if (use || !_packs.IsInstalled(_settings.Get("Characters.Pack")) || _settings.Get("Characters.Pack") == pack.Id) _settings.Set("Characters.Pack", pack.Id);
            Changed();
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            _packNote = $"{Path.GetFileName(file)} was not installed: {error.Message}";
        }
        if (_page.Id == "characters") ShowPage(keepScroll: true);
    }

    private void UsePack(string id)
    {
        if (!_settings.Set("Characters.Pack", id)) return;
        Changed();
        ShowPage(keepScroll: true);
    }

    private void DeletePack(string id)
    {
        _packConfirm = "";
        try
        {
            _packs.Delete(id);
            if (_settings.Get("Characters.Pack") == id) _settings.Set("Characters.Pack", _packs.Installed().FirstOrDefault()?.Id ?? "");
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            _packNote = $"The theme could not be deleted: {error.Message}";
        }
        Changed();
        ShowPage(keepScroll: true);
    }

    /// <summary>The pack in use, as the time page shows it through the day.</summary>
    private FrameworkElement CharacterSample()
    {
        var on = _settings.Get("Characters.Enabled") == "true";
        var moments = new (string Caption, string[] Names)[]
        {
            ("Morning", ["time-morning", "idle"]),
            ("Day", ["time-day", "idle"]),
            ("Evening", ["time-evening", "idle"]),
            ("Night", ["time-night", "sleeping", "idle"]),
            ("On the hour", ["time-hour", "happy"]),
        };
        var items = new (string, FrameworkElement)[moments.Length];
        for (var i = 0; i < moments.Length; i++)
        {
            FrameworkElement picture = HerPicture(72, moments[i].Names) is { } her
                ? new Border { Child = her, Opacity = on ? 1 : 0.45 }
                : new Border { Width = 72, Height = 72, CornerRadius = new CornerRadius(8), Background = new SolidColorBrush(Color.FromArgb(0x22, 0xFF, 0xFF, 0xFF)) };
            items[i] = (moments[i].Caption, picture);
        }
        return Stage(items);
    }

    /// <summary>
    /// The character's picture for the first of the names her pack has, at a size (a GIF shows its first
    /// frame). Null when characters are off or the pack has none of them.
    /// </summary>
    private Image? HerPicture(double size, params string[] names)
    {
        var pack = _settings.Get("Characters.Pack");
        if (LoadPicture(_packs.PictureOf(pack, names), (int)(size * 2)) is not { } source) return null;
        var image = new Image { Source = source, Width = size, Height = size, Stretch = Stretch.Uniform };
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
        // A sticker with its own background gets round corners, as the notch draws it.
        var radius = size * 0.16;
        image.Loaded += (_, _) => image.Clip = new RectangleGeometry(new Rect(0, 0, image.ActualWidth, image.ActualHeight), radius, radius);
        return image;
    }

    /// <summary>Her picture, only while characters are switched on.</summary>
    private Image? HerPictureIfOn(double size, params string[] names) =>
        _settings.Get("Characters.Enabled") == "true" ? HerPicture(size, names) : null;

    private static BitmapSource? LoadPicture(string? path, int pixels)
    {
        if (path is null) return null;
        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.UriSource = new Uri(path);
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
            image.DecodePixelWidth = pixels;
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception error) when (error is IOException or NotSupportedException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException)
        {
            return null;  // a picture that cannot be read is treated as missing
        }
    }
}
