using System.IO;
using System.Text;
using System.Windows.Media.Imaging;
using RePkgStudio.App.Infrastructure;
using RePkgStudio.App.Services;
using RePkgStudio.Core.Models;
using RePkgStudio.Core.Services;

namespace RePkgStudio.App.ViewModels;

/// <summary>一个提取产物（图片、配置、模型、着色器等），按分类展示。</summary>
public sealed class OutputFileViewModel : ObservableObject
{
    private static readonly HashSet<string> TextExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".json", ".txt", ".md", ".xml", ".yaml", ".yml", ".ini", ".cfg",
        ".vert", ".frag", ".glsl", ".hlsl", ".fx", ".vfx", ".shader", ".lua", ".js",
    };

    private BitmapSource? _thumbnail;
    private bool _thumbnailLoaded;
    private string? _textPreview;
    private bool _textPreviewLoaded;

    public OutputFileViewModel(OutputFile model)
    {
        Model = model;
    }

    public OutputFile Model { get; }

    public string FullPath => Model.FullPath;
    public string Name => Model.Name;
    public string RelativePath => Model.RelativePath;
    public string DirectoryLabel => string.IsNullOrEmpty(Model.DirectoryLabel) ? "根目录" : Model.DirectoryLabel;
    public string SizeText => DisplayFormat.Bytes(Model.Size);
    public string ExtensionLabel => Model.ExtensionLabel;
    public OutputCategory Category => Model.Category;
    public bool IsImage => Model.Category == OutputCategory.Images;
    public bool IsVideo => Model.Category == OutputCategory.Video;
    public bool IsText => TextExtensions.Contains(Path.GetExtension(Model.Name));
    /// <summary>用于缩略图与预览的图片路径：图片自身，或视频对应的静态帧；没有则为 null。</summary>
    public string? PreviewImagePath => IsImage
        ? FullPath
        : IsVideo
            ? VideoTextureProcessor.FindPoster(FullPath)
            : null;
    public bool IsMainImage => Model.IsMainImage;
    public string CategoryName => OutputCategories.Get(Model.Category).DisplayName;
    public string DimensionsText => Model.HasDimensions ? DisplayFormat.Dimensions(Model.PixelWidth, Model.PixelHeight) : string.Empty;
    public bool HasDimensions => Model.HasDimensions;
    public string MetaLine => string.IsNullOrEmpty(DimensionsText) ? $"{CategoryName} · {SizeText}" : $"{CategoryName} · {DimensionsText} · {SizeText}";

    public BitmapSource? Thumbnail
    {
        get
        {
            if (!_thumbnailLoaded)
            {
                _thumbnailLoaded = true;
                if (PreviewImagePath is { } imagePath)
                {
                    _thumbnail = ImageLoader.Load(imagePath, 200);
                }
            }

            return _thumbnail;
        }
    }

    public string? TextPreview
    {
        get
        {
            if (_textPreviewLoaded)
            {
                return _textPreview;
            }

            _textPreviewLoaded = true;
            if (!IsText)
            {
                return null;
            }

            try
            {
                using var stream = new FileStream(FullPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
                var buffer = new char[8000];
                var read = reader.ReadBlock(buffer, 0, buffer.Length);
                var text = new string(buffer, 0, read);
                _textPreview = read == buffer.Length ? text + "\n…" : text;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _textPreview = $"无法读取文件内容：{ex.Message}";
            }

            return _textPreview;
        }
    }
}
