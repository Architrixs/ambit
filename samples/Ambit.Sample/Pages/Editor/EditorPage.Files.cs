using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Ambit.Sample.Theme;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Platform.Storage;

namespace Ambit.Sample.Pages.Editor;

public sealed partial class EditorPage
{
    /// <summary>Source-generated metadata, indented: reflection-based System.Text.Json is off in the trimmed browser build.</summary>
    private static readonly AmbitJsonContext JsonIndented = new(new JsonSerializerOptions { WriteIndented = true });

    private Button BuildFileButton()
    {
        var button = Ui.TextButton("export", "File", () => { }, "Import and export");
        var flyout = new Flyout { Placement = PlacementMode.BottomEdgeAlignedRight };

        Button Item(string icon, string text, Func<Task> action)
        {
            var item = Ui.TextButton(icon, text, async () =>
            {
                flyout.Hide();
                try
                {
                    await action();
                }
                catch (Exception ex)
                {
                    ShowMessage($"Failed: {ex.Message}");
                }
            });
            item.HorizontalAlignment = HorizontalAlignment.Stretch;
            item.HorizontalContentAlignment = HorizontalAlignment.Left;
            return item;
        }

        flyout.Content = new StackPanel
        {
            Spacing = 8,
            Width = 220,
            Children =
            {
                Ui.Eyebrow("Export"),
                Item("export", "Ambit JSON", ExportJsonAsync),
                Item("export", "GeoJSON", ExportGeoJsonAsync),
                new Border { Height = 4 },
                Ui.Eyebrow("Import"),
                Item("import", "JSON or GeoJSON", ImportAsync),
                Ui.Body("Without a file picker (some browsers) the text goes through the clipboard instead."),
            },
        };
        button.Flyout = flyout;
        return button;
    }

    private Task ExportJsonAsync()
    {
        var dtos = _controller.Regions.Select(r => _typeRegistry.ToDto(r)).ToList();
        var json = JsonSerializer.Serialize(dtos, JsonIndented.ListRegionDto);
        return SaveTextAsync(json, "ambit-regions.json", "Ambit JSON", "*.json", $"{dtos.Count} shapes as Ambit JSON");
    }

    private Task ExportGeoJsonAsync()
    {
        var json = GeoJsonConverter.ToGeoJson(_controller.Regions);
        return SaveTextAsync(json, "ambit-regions.geojson", "GeoJSON", "*.geojson", $"{_controller.Regions.Count} shapes as GeoJSON");
    }

    private async Task ImportAsync()
    {
        var text = await LoadTextAsync();
        if (string.IsNullOrWhiteSpace(text))
        {
            ShowMessage("Nothing to import");
            return;
        }

        var trimmed = text.TrimStart();
        List<RegionDto> dtos;
        var skipped = 0;
        if (trimmed.StartsWith('['))
        {
            dtos = JsonSerializer.Deserialize(trimmed, AmbitJsonContext.Default.ListRegionDto) ?? new List<RegionDto>();
        }
        else
        {
            var result = GeoJsonConverter.FromGeoJson(trimmed, _typeRegistry);
            dtos = result.Regions.ToList();
            skipped = result.Skipped;
        }

        var regions = dtos.Select(dto => _typeRegistry.CreateRegion(dto)).ToList();
        _hidden.Clear();
        _controller.CancelActiveOperation();
        _controller.SetRegions(regions);
        ShowMessage(skipped > 0 ? $"Imported {regions.Count} shapes, skipped {skipped}" : $"Imported {regions.Count} shapes");
    }

    private async Task SaveTextAsync(string text, string fileName, string typeName, string pattern, string what)
    {
        var topLevel = TopLevel.GetTopLevel(this);
        var storage = topLevel?.StorageProvider;
        if (storage is { CanSave: true })
        {
            var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                SuggestedFileName = fileName,
                FileTypeChoices = new[] { new FilePickerFileType(typeName) { Patterns = new[] { pattern } } },
            });
            if (file is null) return;
            await using var stream = await file.OpenWriteAsync();
            await using var writer = new StreamWriter(stream);
            await writer.WriteAsync(text);
            ShowMessage($"Saved {what}");
            return;
        }

        if (topLevel?.Clipboard is { } clipboard)
        {
            await clipboard.SetTextAsync(text);
            ShowMessage($"Copied {what} to the clipboard");
            return;
        }

        ShowMessage("No file picker or clipboard available");
    }

    private async Task<string?> LoadTextAsync()
    {
        var topLevel = TopLevel.GetTopLevel(this);
        var storage = topLevel?.StorageProvider;
        if (storage is { CanOpen: true })
        {
            var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                AllowMultiple = false,
                FileTypeFilter = new[]
                {
                    new FilePickerFileType("Ambit JSON or GeoJSON") { Patterns = new[] { "*.json", "*.geojson" } },
                },
            });
            if (files.Count == 0) return null;
            await using var stream = await files[0].OpenReadAsync();
            using var reader = new StreamReader(stream);
            return await reader.ReadToEndAsync();
        }

        if (topLevel?.Clipboard is { } clipboard)
        {
#pragma warning disable CS0618 // TryGetTextAsync is newer than some 11.3 targets we test against
            return await clipboard.GetTextAsync();
#pragma warning restore CS0618
        }

        return null;
    }
}
