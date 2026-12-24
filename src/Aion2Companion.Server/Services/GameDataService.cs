using System.Text.Json;
using Aion2Companion.Server.Models;

namespace Aion2Companion.Server.Services;

public class GameDataService
{
    private static readonly HashSet<string> InterestingExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".pak", ".ucas", ".utoc", ".json", ".csv", ".xml", ".dat", ".ini", ".cfg"
    };

    private readonly ConfigStore _store;
    private readonly Aion2CatalogService _catalog;

    public GameDataService(ConfigStore store, Aion2CatalogService catalog)
    {
        _store = store;
        _catalog = catalog;
    }

    public object GetStats() => new
    {
        skillsCount = _catalog.SkillsCount,
        mobsCount = _catalog.MobsCount,
        bossesCount = _catalog.BossesCount,
        customCount = _store.GetGameData().Count
    };

    public List<GameDataEntryDto> Query(string? query, string? category)
    {
        var all = _store.GetGameData();
        IEnumerable<GameDataEntryDto> filtered = all;

        if (!string.IsNullOrWhiteSpace(category) &&
            !string.Equals(category, "all", StringComparison.OrdinalIgnoreCase))
        {
            var cat = category.Trim();
            filtered = filtered.Where(e =>
                string.Equals(e.Category, cat, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(query))
        {
            var q = query.Trim();
            filtered = filtered.Where(e =>
                e is not null && (
                (e.Name ?? "").Contains(q, StringComparison.OrdinalIgnoreCase) ||
                (e.SubCategory ?? "").Contains(q, StringComparison.OrdinalIgnoreCase) ||
                (e.Description ?? "").Contains(q, StringComparison.OrdinalIgnoreCase) ||
                (e.Rarity ?? "").Contains(q, StringComparison.OrdinalIgnoreCase) ||
                (e.Stats is not null && e.Stats.Any(kv =>
                    (kv.Key ?? "").Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    (kv.Value ?? "").Contains(q, StringComparison.OrdinalIgnoreCase)))));
        }

        var merged = filtered.ToList();
        var seen = new HashSet<string>(
            merged.Select(e => $"{e.Category}:{e.Name}"),
            StringComparer.OrdinalIgnoreCase);

        var remaining = 100 - merged.Count;
        if (remaining > 0)
        {
            var catalogMatches = _catalog.SearchCatalog(query, category, remaining);
            foreach (var item in catalogMatches)
            {
                if (merged.Count >= 100) break;
                if (seen.Add($"{item.Category}:{item.Name}"))
                    merged.Add(item);
            }
        }

        return merged;
    }

    public object Import(GameDataImportRequest request)
    {
        int importedEntries = 0;
        var foundFiles = new List<object>();
        bool? pathExists = null;
        string message;

        if (request.Entries is { Count: > 0 })
        {
            var normalized = new List<GameDataEntryDto>();
            foreach (var entry in request.Entries)
            {
                if (string.IsNullOrWhiteSpace(entry.Name))
                    continue;

                entry.Id = string.IsNullOrWhiteSpace(entry.Id)
                    ? "imp-" + Guid.NewGuid().ToString("N")[..8]
                    : entry.Id.Trim();
                entry.Category = NormalizeCategory(entry.Category);
                entry.Rarity = string.IsNullOrWhiteSpace(entry.Rarity) ? "Unique" : entry.Rarity.Trim();
                entry.Stats ??= new Dictionary<string, string>();
                entry.Source = "imported";
                normalized.Add(entry);
            }

            if (normalized.Count > 0)
            {
                _store.Update("gamedata.json", ConfigStore.CreateDefaultGameData, current =>
                {
                    var map = new Dictionary<string, GameDataEntryDto>(StringComparer.OrdinalIgnoreCase);
                    foreach (var existing in current)
                    {
                        if (existing is not null && !string.IsNullOrWhiteSpace(existing.Id))
                            map[existing.Id] = existing;
                    }
                    foreach (var item in normalized)
                    {
                        map[item.Id] = item;
                    }
                    return map.Values.ToList();
                });
                importedEntries = normalized.Count;
            }
        }

        if (!string.IsNullOrWhiteSpace(request.ScanClientPath))
        {
            var rawPath = request.ScanClientPath.Trim().Trim('"');
            pathExists = Directory.Exists(rawPath);

            if (pathExists == true)
            {
                var scannedJsonImported = 0;
                try
                {
                    var options = new EnumerationOptions
                    {
                        RecurseSubdirectories = true,
                        IgnoreInaccessible = true,
                        MaxRecursionDepth = 4
                    };

                    foreach (var filePath in Directory.EnumerateFiles(rawPath, "*", options))
                    {
                        if (foundFiles.Count >= 120)
                            break;

                        var ext = Path.GetExtension(filePath);
                        if (!InterestingExtensions.Contains(ext))
                            continue;

                        var info = new FileInfo(filePath);
                        var relPath = Path.GetRelativePath(rawPath, filePath);
                        foundFiles.Add(new
                        {
                            name = info.Name,
                            relativePath = relPath,
                            extension = ext.ToLowerInvariant(),
                            sizeKb = Math.Round(info.Length / 1024.0, 1)
                        });

                        if (ext.Equals(".json", StringComparison.OrdinalIgnoreCase) && info.Length <= 512 * 1024)
                        {
                            scannedJsonImported += TryImportJsonFile(filePath);
                        }
                    }
                }
                catch (Exception ex)
                {
                    return new
                    {
                        ok = false,
                        importedCount = importedEntries,
                        scannedPath = rawPath,
                        pathExists = true,
                        foundFiles,
                        totalCount = _store.GetGameData().Count,
                        message = $"Ordner-Scan teilweise fehlgeschlagen: {ex.Message}"
                    };
                }

                importedEntries += scannedJsonImported;
                message = foundFiles.Count > 0
                    ? $"Client-Ordner gescannt: {foundFiles.Count} Daten-/Paketdateien gefunden" +
                      (scannedJsonImported > 0 ? $" und {scannedJsonImported} JSON-Einträge importiert." : " (schreibgeschützter Scan).")
                    : "Client-Ordner gefunden, aber keine .pak/.json/.dat Dateien in den obersten 4 Ebenen entdeckt.";
            }
            else
            {
                message = $"Pfad nicht gefunden: {rawPath}";
            }
        }
        else
        {
            message = importedEntries > 0
                ? $"{importedEntries} Einträge erfolgreich importiert."
                : "Keine gültigen Einträge oder Client-Pfad angegeben.";
        }

        return new
        {
            ok = pathExists != false,
            importedCount = importedEntries,
            scannedPath = request.ScanClientPath,
            pathExists,
            foundFiles,
            totalCount = _store.GetGameData().Count,
            message
        };
    }

    private int TryImportJsonFile(string filePath)
    {
        try
        {
            var text = File.ReadAllText(filePath);
            using var doc = JsonDocument.Parse(text);
            if (doc.RootElement.ValueKind != JsonValueKind.Array)
                return 0;

            var parsed = JsonSerializer.Deserialize<List<GameDataEntryDto>>(text, ConfigStore.JsonOptions);
            if (parsed is null || parsed.Count == 0)
                return 0;

            var valid = parsed.Where(e => !string.IsNullOrWhiteSpace(e.Name)).Take(100).ToList();
            if (valid.Count == 0)
                return 0;

            foreach (var item in valid)
            {
                item.Id = string.IsNullOrWhiteSpace(item.Id)
                    ? "scan-" + Guid.NewGuid().ToString("N")[..8]
                    : item.Id.Trim();
                item.Category = NormalizeCategory(item.Category);
                item.Source = "imported";
                item.Stats ??= new Dictionary<string, string>();
            }

            _store.Update("gamedata.json", ConfigStore.CreateDefaultGameData, current =>
            {
                var map = new Dictionary<string, GameDataEntryDto>(StringComparer.OrdinalIgnoreCase);
                foreach (var existing in current)
                {
                    if (existing is not null && !string.IsNullOrWhiteSpace(existing.Id))
                        map[existing.Id] = existing;
                }
                foreach (var item in valid)
                    map[item.Id] = item;
                return map.Values.ToList();
            });

            return valid.Count;
        }
        catch
        {
            return 0;
        }
    }

    private static string NormalizeCategory(string? category)
    {
        var c = (category ?? "item").Trim().ToLowerInvariant();
        return c is "item" or "skill" or "stigma" or "boss" ? c : "item";
    }
}
