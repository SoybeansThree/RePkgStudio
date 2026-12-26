using RePkgStudio.Core.Models;

namespace RePkgStudio.Core.Services;

/// <summary>扫描源文件夹中的 PKG，并匹配壁纸引擎项目信息与封面。</summary>
public sealed class WallpaperScanner
{
    public Task<ScanResult> ScanAsync(ScanOptions options, CancellationToken cancellationToken = default) =>
        Task.Run(() => Scan(options, cancellationToken), cancellationToken);

    public ScanResult Scan(ScanOptions options, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(options);

        var sourceRoot = PathUtil.NormalizeFullPath(options.SourceFolder);
        if (sourceRoot.Length == 0 || !Directory.Exists(sourceRoot))
        {
            throw new DirectoryNotFoundException($"源文件夹不存在：{options.SourceFolder}");
        }

        var outputRoot = PathUtil.NormalizeFullPath(options.OutputRoot);
        if (outputRoot.Length == 0)
        {
            throw new ArgumentException("输出目录不能为空。", nameof(options));
        }

        var warnings = new List<string>();
        var warningSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Warn(string message)
        {
            if (warningSet.Add(message) && warnings.Count < 100)
            {
                warnings.Add(message);
            }
        }

        var overrideLookup = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (options.CoverOverrides is not null)
        {
            foreach (var pair in options.CoverOverrides)
            {
                var key = PathUtil.NormalizeFullPath(pair.Key);
                if (key.Length > 0)
                {
                    overrideLookup[key] = pair.Value;
                }
            }
        }

        var enumerateOptions = new EnumerationOptions
        {
            RecurseSubdirectories = options.Recursive,
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint,
            MatchCasing = MatchCasing.CaseInsensitive,
            ReturnSpecialDirectories = false,
        };

        var pkgPaths = new List<string>();
        foreach (var path in Directory.EnumerateFiles(sourceRoot, "*", enumerateOptions))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!path.EndsWith(".pkg", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var full = PathUtil.NormalizeFullPath(path);
            if (full.Length == 0 || PathUtil.IsWithinOrEqual(full, outputRoot))
            {
                continue;
            }

            pkgPaths.Add(full);
        }

        pkgPaths = pkgPaths
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var drafts = new List<Draft>();
        foreach (var group in pkgPaths.GroupBy(p => Path.GetDirectoryName(p) ?? sourceRoot, StringComparer.OrdinalIgnoreCase))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var directory = group.Key;
            var directoryName = Path.GetFileName(directory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            if (string.IsNullOrWhiteSpace(directoryName))
            {
                directoryName = "未命名";
            }

            var projectResult = WallpaperProjectReader.Read(directory);
            if (projectResult.Warning is not null)
            {
                Warn(projectResult.Warning);
            }

            var project = projectResult.Info;
            var isWallpaperEngine = project?.IsWallpaperEngine == true;
            var workshopId = isWallpaperEngine ? ResolveWorkshopId(directoryName, project) : null;
            var projectType = isWallpaperEngine ? project?.Type : null;
            var typeLabel = DisplayFormat.TypeLabel(projectType, isWallpaperEngine);
            var automaticCover = CoverResolver.ResolveAuto(directory, project);
            var packages = group.OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToList();

            foreach (var pkgPath in packages)
            {
                cancellationToken.ThrowIfCancellationRequested();

                FileInfo fileInfo;
                try
                {
                    fileInfo = new FileInfo(pkgPath);
                    if (!fileInfo.Exists)
                    {
                        continue;
                    }

                    _ = fileInfo.Length;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    Warn($"无法读取 PKG，已跳过：{pkgPath}（{ex.Message}）");
                    continue;
                }

                var pkgBaseName = Path.GetFileNameWithoutExtension(pkgPath);
                var baseTitle = ResolveBaseTitle(project, pkgBaseName, directoryName, isWallpaperEngine);
                if (packages.Count > 1)
                {
                    baseTitle = $"{baseTitle} · {pkgBaseName}";
                }

                var baseFolder = PathUtil.SanitizeFileName(baseTitle, 70);
                var suffix = ResolveFolderSuffix(baseFolder, workshopId, isWallpaperEngine, pkgBaseName, directoryName);
                var folderName = suffix is null ? baseFolder : $"{baseFolder} [{suffix}]";
                var cover = CoverResolver.ApplyOverride(
                    automaticCover,
                    overrideLookup.TryGetValue(pkgPath, out var overridePath) ? overridePath : null);

                drafts.Add(new Draft
                {
                    PkgPath = pkgPath,
                    SourceDirectory = directory,
                    Title = baseTitle,
                    PkgFileName = fileInfo.Name,
                    PkgBaseName = pkgBaseName,
                    FolderName = folderName,
                    WorkshopId = workshopId,
                    IsWallpaperEngine = isWallpaperEngine,
                    ProjectType = projectType,
                    TypeLabel = typeLabel,
                    CoverPath = cover.Path,
                    CoverOrigin = cover.Origin,
                    ProjectJsonPath = isWallpaperEngine && File.Exists(Path.Combine(directory, "project.json"))
                        ? Path.Combine(directory, "project.json")
                        : null,
                    PkgSize = fileInfo.Length,
                    PkgLastWriteUtc = fileInfo.LastWriteTimeUtc,
                });
            }
        }

        ResolveFolderCollisions(drafts);

        var items = new List<WallpaperItem>(drafts.Count);
        foreach (var draft in drafts)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var outputDirectory = Path.Combine(outputRoot, draft.FolderName);
            var manifest = OutputManifestStore.TryRead(outputDirectory);
            var state = ExtractionState.NotExtracted;
            var hasStaleOutput = false;

            if (manifest is not null)
            {
                if (manifest.ExitCode == 0 && manifest.MatchesSource(draft.PkgSize, draft.PkgLastWriteUtc))
                {
                    state = ExtractionState.Succeeded;
                }
                else
                {
                    hasStaleOutput = true;
                }
            }

            var searchIndex = string.Join(
                "\n",
                draft.Title,
                draft.WorkshopId,
                draft.PkgFileName,
                draft.SourceDirectory,
                draft.TypeLabel,
                draft.ProjectType,
                draft.IsWallpaperEngine ? "壁纸引擎 wallpaper engine" : "独立 pkg");

            items.Add(new WallpaperItem
            {
                Id = PathUtil.HashShort("pkg:" + draft.PkgPath.ToLowerInvariant(), 12),
                PkgPath = draft.PkgPath,
                SourceDirectory = draft.SourceDirectory,
                Title = draft.Title,
                PkgFileName = draft.PkgFileName,
                PkgBaseName = draft.PkgBaseName,
                OutputFolderName = draft.FolderName,
                OutputDirectory = outputDirectory,
                WorkshopId = draft.WorkshopId,
                IsWallpaperEngine = draft.IsWallpaperEngine,
                ProjectType = draft.ProjectType,
                TypeLabel = draft.TypeLabel,
                CoverPath = draft.CoverPath,
                CoverOrigin = draft.CoverOrigin,
                ProjectJsonPath = draft.ProjectJsonPath,
                PkgSize = draft.PkgSize,
                PkgLastWriteUtc = draft.PkgLastWriteUtc,
                Manifest = manifest,
                State = state,
                HasStaleOutput = hasStaleOutput,
                SearchIndex = searchIndex,
            });
        }

        items.Sort((left, right) =>
        {
            var byDirectory = StringComparer.OrdinalIgnoreCase.Compare(left.SourceDirectory, right.SourceDirectory);
            return byDirectory != 0
                ? byDirectory
                : StringComparer.OrdinalIgnoreCase.Compare(left.PkgFileName, right.PkgFileName);
        });

        return new ScanResult
        {
            SourceFolder = sourceRoot,
            Items = items,
            Warnings = warnings,
        };
    }

    private static string ResolveBaseTitle(
        WallpaperProjectInfo? project,
        string pkgBaseName,
        string directoryName,
        bool isWallpaperEngine)
    {
        if (!string.IsNullOrWhiteSpace(project?.Title))
        {
            return project.Title.Trim();
        }

        if (isWallpaperEngine || pkgBaseName.Equals("scene", StringComparison.OrdinalIgnoreCase))
        {
            return directoryName;
        }

        return pkgBaseName;
    }

    private static string? ResolveWorkshopId(string directoryName, WallpaperProjectInfo? project)
    {
        if (IsAllDigits(directoryName))
        {
            return directoryName;
        }

        var id = project?.WorkshopId;
        return string.IsNullOrWhiteSpace(id) ? null : id.Trim();
    }

    private static string? ResolveFolderSuffix(
        string baseFolder,
        string? workshopId,
        bool isWallpaperEngine,
        string pkgBaseName,
        string directoryName)
    {
        string? suffix = null;
        if (isWallpaperEngine && !string.IsNullOrWhiteSpace(workshopId) && IsAllDigits(workshopId))
        {
            suffix = workshopId;
        }
        else if (isWallpaperEngine)
        {
            suffix = PathUtil.SanitizeFileName(directoryName, 50);
        }
        else if (pkgBaseName.Equals("scene", StringComparison.OrdinalIgnoreCase))
        {
            suffix = PathUtil.SanitizeFileName(directoryName, 50);
        }

        if (string.IsNullOrWhiteSpace(suffix) ||
            string.Equals(suffix, baseFolder, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return suffix;
    }

    private static void ResolveFolderCollisions(List<Draft> drafts)
    {
        var duplicateGroups = drafts
            .GroupBy(d => d.FolderName, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1)
            .ToList();
        if (duplicateGroups.Count == 0)
        {
            return;
        }

        var used = new HashSet<string>(
            drafts.Select(d => d.FolderName).Where(name => drafts.Count(x => string.Equals(x.FolderName, name, StringComparison.OrdinalIgnoreCase)) == 1),
            StringComparer.OrdinalIgnoreCase);

        foreach (var group in duplicateGroups)
        {
            foreach (var draft in group)
            {
                var stem = PathUtil.SanitizeFileName(draft.FolderName, 96);
                var hash = PathUtil.HashShort(draft.PkgPath.ToLowerInvariant(), 6);
                var candidate = $"{stem} [{hash}]";
                var counter = 2;
                while (!used.Add(candidate))
                {
                    candidate = $"{stem} [{hash}-{counter++}]";
                }

                draft.FolderName = candidate;
            }
        }
    }

    private static bool IsAllDigits(string text)
    {
        if (text.Length == 0)
        {
            return false;
        }

        foreach (var ch in text)
        {
            if (ch is < '0' or > '9')
            {
                return false;
            }
        }

        return true;
    }

    private sealed class Draft
    {
        public required string PkgPath { get; init; }
        public required string SourceDirectory { get; init; }
        public required string Title { get; init; }
        public required string PkgFileName { get; init; }
        public required string PkgBaseName { get; init; }
        public required string FolderName { get; set; }
        public string? WorkshopId { get; init; }
        public bool IsWallpaperEngine { get; init; }
        public string? ProjectType { get; init; }
        public required string TypeLabel { get; init; }
        public string? CoverPath { get; init; }
        public required string CoverOrigin { get; init; }
        public string? ProjectJsonPath { get; init; }
        public long PkgSize { get; init; }
        public DateTime PkgLastWriteUtc { get; init; }
    }
}
