using RePkgStudio.Core.Models;

namespace RePkgStudio.Core.Services;

/// <summary>按文件扩展名与目录约定，把 RePKG 产物分为图片、场景配置、材质、模型、着色器等。</summary>
public static class OutputClassifier
{
    private static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".gif", ".webp", ".bmp", ".tga", ".dds",
    };

    private static readonly HashSet<string> ShaderExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".vert", ".frag", ".glsl", ".hlsl", ".shader", ".fx", ".wgsl", ".comp", ".geom", ".tesc", ".tese",
    };

    private static readonly HashSet<string> ModelExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".obj", ".fbx", ".gltf", ".glb", ".mdl", ".md5mesh", ".smd",
    };

    private static readonly HashSet<string> MaterialExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mtl", ".mat",
    };

    private static readonly HashSet<string> VideoExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".mp4", ".mov", ".m4v", ".webm", ".mkv", ".avi",
    };

    private static readonly string[] EffectDirectoryHints = ["particles", "particle", "effects", "effect"];

    public static OutputCategory Classify(string relativePath)
    {
        var normalized = relativePath.Replace('\\', '/').TrimStart('/');
        var extension = Path.GetExtension(normalized);
        if (string.IsNullOrEmpty(extension))
        {
            return OutputCategory.Other;
        }

        var fileName = Path.GetFileName(normalized).ToLowerInvariant();
        if (extension.Equals(".json", StringComparison.OrdinalIgnoreCase))
        {
            if (fileName is "scene.json" or "project.json")
            {
                return OutputCategory.Scene;
            }

            if (fileName.EndsWith(".tex-json", StringComparison.OrdinalIgnoreCase))
            {
                return OutputCategory.RawTextures;
            }

            var segments = normalized.ToLowerInvariant().Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (segments.Any(s => s is "materials" or "material"))
            {
                return OutputCategory.Materials;
            }

            if (segments.Any(s => s.Contains("shader", StringComparison.Ordinal)))
            {
                return OutputCategory.Shaders;
            }

            if (segments.Any(s => s is "particles" or "particle"))
            {
                return OutputCategory.Particles;
            }

            if (segments.Any(s => s is "effects" or "effect"))
            {
                return OutputCategory.Particles;
            }

            if (segments.Any(s => s is "models" or "model"))
            {
                return OutputCategory.Models;
            }

            return OutputCategory.Scene;
        }

        if (extension.Equals(".tex", StringComparison.OrdinalIgnoreCase) ||
            fileName.EndsWith(".tex-json", StringComparison.OrdinalIgnoreCase))
        {
            return OutputCategory.RawTextures;
        }

        if (ImageExtensions.Contains(extension))
        {
            return OutputCategory.Images;
        }

        if (VideoExtensions.Contains(extension))
        {
            return OutputCategory.Video;
        }

        if (ShaderExtensions.Contains(extension))
        {
            return OutputCategory.Shaders;
        }

        if (ModelExtensions.Contains(extension))
        {
            return OutputCategory.Models;
        }

        if (MaterialExtensions.Contains(extension))
        {
            return OutputCategory.Materials;
        }

        var lowered = normalized.ToLowerInvariant();
        var parts = lowered.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Any(p => p is "shaders" or "shader"))
        {
            return OutputCategory.Shaders;
        }

        if (parts.Any(p => p is "models" or "model"))
        {
            return OutputCategory.Models;
        }

        if (parts.Any(p => p is "materials" or "material"))
        {
            return OutputCategory.Materials;
        }

        if (parts.Any(p => EffectDirectoryHints.Contains(p)))
        {
            return OutputCategory.Particles;
        }

        return OutputCategory.Other;
    }

    public static List<OutputFile> CollectFiles(string outputDirectory)
    {
        var files = new List<OutputFile>();
        if (!Directory.Exists(outputDirectory))
        {
            return files;
        }

        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint,
            ReturnSpecialDirectories = false,
        };

        foreach (var fullPath in Directory.EnumerateFiles(outputDirectory, "*", options))
        {
            var name = Path.GetFileName(fullPath);
            if (name.Equals(OutputManifest.FileName, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            FileInfo info;
            try
            {
                info = new FileInfo(fullPath);
                _ = info.Length;
            }
            catch
            {
                continue;
            }

            var relative = Path.GetRelativePath(outputDirectory, fullPath).Replace('\\', '/');
            var category = Classify(relative);
            int width = 0;
            int height = 0;
            if (category == OutputCategory.Images)
            {
                ImageProbe.TryReadDimensions(fullPath, out width, out height);
            }

            files.Add(new OutputFile
            {
                FullPath = fullPath,
                RelativePath = relative,
                Name = name,
                ExtensionLabel = string.IsNullOrEmpty(info.Extension) ? "FILE" : info.Extension.TrimStart('.').ToUpperInvariant(),
                Size = info.Length,
                ModifiedUtc = info.LastWriteTimeUtc,
                Category = category,
                PixelWidth = width,
                PixelHeight = height,
            });
        }

        files.Sort((left, right) =>
        {
            var byCategory = ((int)left.Category).CompareTo((int)right.Category);
            if (byCategory != 0)
            {
                return byCategory;
            }

            var leftDepth = left.RelativePath.Count(c => c == '/');
            var rightDepth = right.RelativePath.Count(c => c == '/');
            var byDepth = leftDepth.CompareTo(rightDepth);
            return byDepth != 0
                ? byDepth
                : StringComparer.OrdinalIgnoreCase.Compare(left.RelativePath, right.RelativePath);
        });

        return files;
    }

    /// <summary>优先选择根目录下像封面的图片，其次选择分辨率最大的图片。</summary>
    public static OutputFile? SelectMainImage(IReadOnlyList<OutputFile> files)
    {
        var images = files.Where(f => f.Category == OutputCategory.Images).ToList();
        if (images.Count == 0)
        {
            return null;
        }

        static int CoverScore(OutputFile file)
        {
            var name = Path.GetFileNameWithoutExtension(file.Name).ToLowerInvariant();
            var depth = file.RelativePath.Count(c => c == '/');
            var score = 0;
            if (name is "preview" or "cover") score += 100;
            if (name.Contains("preview") || name.Contains("cover")) score += 30;
            if (depth == 0) score += 20;
            return score;
        }

        return images
            .OrderByDescending(CoverScore)
            .ThenByDescending(f => (long)f.PixelWidth * f.PixelHeight)
            .ThenBy(f => f.RelativePath, StringComparer.OrdinalIgnoreCase)
            .First();
    }

    public static bool ImageExists(string? relativePath, string outputDirectory)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
        {
            return false;
        }

        try
        {
            var full = Path.GetFullPath(Path.Combine(outputDirectory, relativePath));
            return PathUtil.IsStrictlyUnder(full, outputDirectory) && File.Exists(full);
        }
        catch
        {
            return false;
        }
    }
}
