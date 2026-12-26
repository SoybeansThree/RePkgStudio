using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace RePkgStudio.Core.Services;

/// <summary>手动为 PKG 指定的封面（键为 PKG 完整路径）。</summary>
public sealed class CoverOverrideStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly string _file;
    private readonly Dictionary<string, string> _items = new(StringComparer.OrdinalIgnoreCase);

    public CoverOverrideStore(string file)
    {
        _file = file;
        Load();
    }

    public IReadOnlyDictionary<string, string> Snapshot()
    {
        var copy = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in _items)
        {
            copy[pair.Key] = pair.Value;
        }

        return copy;
    }

    public string? Get(string pkgPath)
    {
        var key = PathUtil.NormalizeFullPath(pkgPath);
        return _items.TryGetValue(key, out var value) ? value : null;
    }

    public bool HasEntry(string pkgPath) => _items.ContainsKey(PathUtil.NormalizeFullPath(pkgPath));

    public void Set(string pkgPath, string coverPath)
    {
        _items[PathUtil.NormalizeFullPath(pkgPath)] = PathUtil.NormalizeFullPath(coverPath);
        Save();
    }

    public bool Remove(string pkgPath)
    {
        var removed = _items.Remove(PathUtil.NormalizeFullPath(pkgPath));
        if (removed)
        {
            Save();
        }

        return removed;
    }

    private void Load()
    {
        if (!File.Exists(_file))
        {
            return;
        }

        try
        {
            var json = File.ReadAllText(_file, Encoding.UTF8);
            var items = JsonSerializer.Deserialize<Dictionary<string, string>>(json);
            if (items is null)
            {
                return;
            }

            _items.Clear();
            foreach (var pair in items)
            {
                var key = PathUtil.NormalizeFullPath(pair.Key);
                var value = PathUtil.NormalizeFullPath(pair.Value);
                if (key.Length > 0 && value.Length > 0)
                {
                    _items[key] = value;
                }
            }
        }
        catch
        {
            // 封面映射损坏时忽略，下次保存会重新生成
            _items.Clear();
        }
    }

    private void Save()
    {
        var directory = Path.GetDirectoryName(_file);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var json = JsonSerializer.Serialize(_items, Options);
        var temp = _file + ".tmp";
        File.WriteAllText(temp, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        File.Move(temp, _file, overwrite: true);
    }
}
