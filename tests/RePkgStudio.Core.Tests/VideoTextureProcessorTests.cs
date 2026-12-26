using System.Buffers.Binary;
using System.Text;
using RePkgStudio.Core.Models;
using RePkgStudio.Core.Services;
using Xunit;

namespace RePkgStudio.Core.Tests;

public class VideoTextureProcessorTests
{
    private const string DefaultRePkgPath = @"D:\repkg\RePKG.exe";
    private const string DefaultVideoPkgPath = @"D:\Valve\steamapps\workshop\content\431960\3768334798\scene.pkg";

    [Fact]
    public void TryReadVideoInfo_ParsesQuickTimePayloadAndExtractsVerbatimCopy()
    {
        using var temp = new TestPaths("RePkgStudio.VideoTexTests");
        var payload = CreateQuickTimePayload();
        var texPath = temp.Combine("wallpaper.tex");
        File.WriteAllBytes(texPath, CreateVideoTex(payload));

        Assert.True(VideoTextureProcessor.TryReadVideoInfo(texPath, out var info));
        Assert.NotNull(info);
        Assert.Equal("qt", info!.Brand.Trim());
        Assert.Equal(".mov", info.Extension);
        Assert.Equal(0x5B, info.PayloadOffset);
        Assert.Equal(payload.Length, info.PayloadLength);

        Assert.True(VideoTextureProcessor.TryExtractEmbeddedVideo(texPath, out var videoPath));
        Assert.NotNull(videoPath);
        Assert.EndsWith(".mov", videoPath, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(payload, File.ReadAllBytes(videoPath!));
        Assert.Null(VideoTextureProcessor.FindPoster(videoPath!));
        var posterPath = temp.Combine("wallpaper_still.jpg");
        File.WriteAllBytes(posterPath, [1]);
        Assert.Equal(posterPath, VideoTextureProcessor.FindPoster(videoPath!));

        // 再次调用应复用已导出的视频，而不是失败或重复写入。
        Assert.True(VideoTextureProcessor.TryExtractEmbeddedVideo(texPath, out var secondPath));
        Assert.Equal(videoPath, secondPath);
    }

    [Fact]
    public void TryReadVideoInfo_RejectsNonVideoData()
    {
        using var temp = new TestPaths("RePkgStudio.VideoTexTests");
        var texPath = temp.Combine("ordinary.tex");
        var data = new byte[256];
        Encoding.ASCII.GetBytes("TEXV0005").CopyTo(data, 0);
        Encoding.ASCII.GetBytes("TEXI0001").CopyTo(data, 9);
        Encoding.ASCII.GetBytes("TEXB0002").CopyTo(data, 0x2E);
        File.WriteAllBytes(texPath, data);

        Assert.False(VideoTextureProcessor.TryReadVideoInfo(texPath, out var info));
        Assert.Null(info);
        Assert.False(VideoTextureProcessor.TryExtractEmbeddedVideo(texPath, out var videoPath));
        Assert.Null(videoPath);
    }

    [Fact]
    public async Task ProcessAsync_WithStillDisabled_ExportsVideoWithoutCallingFfmpeg()
    {
        using var temp = new TestPaths("RePkgStudio.VideoStillToggleTests");
        var payload = CreateQuickTimePayload();
        File.WriteAllBytes(temp.Combine("clip.tex"), CreateVideoTex(payload));

        var summary = await VideoTextureProcessor.ProcessAsync(
            temp.Root,
            configuredFfmpegPath: temp.Combine("missing-ffmpeg", "ffmpeg.exe"),
            extractStill: false);

        Assert.Equal(1, summary.VideoCount);
        Assert.Equal(0, summary.StillCount);
        Assert.False(summary.FfmpegAvailable);
        Assert.False(summary.StillExtractionEnabled);
        Assert.Empty(summary.Notes);
        Assert.Equal(payload, File.ReadAllBytes(temp.Combine("clip.mov")));
        Assert.False(File.Exists(temp.Combine("clip_still.jpg")));
        Assert.Contains("已关闭静帧截取", summary.LogLine);
    }

    [Fact]
    public async Task ExtractAsync_VideoTexturePackage_ExportsEmbeddedVideoAndStillFrame()
    {
        // 集成测试：测试本机没有 RePKG 或该视频贴图测试包时自动跳过。
        var exe = Environment.GetEnvironmentVariable("REPKGSTUDIO_TEST_REPKG") ?? DefaultRePkgPath;
        var pkg = Environment.GetEnvironmentVariable("REPKGSTUDIO_TEST_VIDEO_PKG") ?? DefaultVideoPkgPath;
        if (!File.Exists(exe) || !File.Exists(pkg))
        {
            return;
        }

        using var temp = new TestPaths("RePkgStudio.VideoIntegrationTests");
        var outputRoot = temp.Combine("output");
        var outputDirectory = Path.Combine(outputRoot, "Endfield [3768334798]");
        var ffmpeg = FfmpegLocator.Find();
        var request = new ExtractionRequest
        {
            RePkgPath = exe,
            RePkgVersion = "test",
            PkgPath = pkg,
            OutputRoot = outputRoot,
            OutputDirectory = outputDirectory,
            Title = "Endfield Arcane EP",
            WorkshopId = "3768334798",
            OutputFolderName = "Endfield [3768334798]",
            FfmpegPath = ffmpeg,
        };

        var progress = new List<ExtractionProgress>();
        var result = await new ExtractionService().ExtractAsync(request, progress.Add);

        Assert.True(result.Success, result.ErrorMessage + Environment.NewLine + result.Log);
        Assert.Contains(progress, p => p.Status == "正在检查并处理视频贴图…");

        // 视频贴图被另存为内嵌的 QuickTime 视频，原始 TEX 仍然保留。
        var video = Assert.Single(result.Files, f => f.Category == OutputCategory.Video);
        Assert.EndsWith(".mov", video.Name, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(result.Files, f => f.Category == OutputCategory.RawTextures && f.Name.EndsWith(".tex", StringComparison.OrdinalIgnoreCase));
        Assert.Contains("视频贴图", result.Log);
        Assert.NotNull(result.Manifest);
        Assert.Equal(result.Warnings, result.Manifest!.Warnings);

        var finalRoot = Path.GetFullPath(outputDirectory);
        foreach (var file in result.Files)
        {
            Assert.StartsWith(finalRoot + Path.DirectorySeparatorChar, Path.GetFullPath(file.FullPath), StringComparison.OrdinalIgnoreCase);
            Assert.True(File.Exists(file.FullPath), $"提取结果中的文件不存在：{file.FullPath}");
        }

        if (ffmpeg is not null)
        {
            var posterPath = VideoTextureProcessor.FindPoster(video.FullPath);
            Assert.NotNull(posterPath);
            Assert.EndsWith("_still.jpg", posterPath, StringComparison.OrdinalIgnoreCase);
            Assert.Contains(result.Files, f => f.Category == OutputCategory.Images && string.Equals(f.FullPath, posterPath, StringComparison.OrdinalIgnoreCase));
            Assert.Equal(OutputCategory.Images, result.Files.Single(f => f.IsMainImage).Category);
            Assert.Empty(result.Warnings);
            Assert.Contains("截取 1 张静态图", result.Log);
        }
        else
        {
            Assert.NotEmpty(result.Warnings);
            Assert.Contains(result.Warnings, w => w.Contains("FFmpeg", StringComparison.OrdinalIgnoreCase));
        }
    }

    [Fact]
    public async Task ExtractAsync_VideoTexturePackage_WhenStillDisabled_ExportsVideoWithoutStillFrame()
    {
        var exe = Environment.GetEnvironmentVariable("REPKGSTUDIO_TEST_REPKG") ?? DefaultRePkgPath;
        var pkg = Environment.GetEnvironmentVariable("REPKGSTUDIO_TEST_VIDEO_PKG") ?? DefaultVideoPkgPath;
        if (!File.Exists(exe) || !File.Exists(pkg))
        {
            return;
        }

        using var temp = new TestPaths("RePkgStudio.VideoStillDisabledIntegrationTests");
        var outputRoot = temp.Combine("output");
        var outputDirectory = Path.Combine(outputRoot, "Endfield [3768334798]");
        var request = new ExtractionRequest
        {
            RePkgPath = exe,
            RePkgVersion = "test",
            PkgPath = pkg,
            OutputRoot = outputRoot,
            OutputDirectory = outputDirectory,
            Title = "Endfield Arcane EP",
            WorkshopId = "3768334798",
            OutputFolderName = "Endfield [3768334798]",
            FfmpegPath = FfmpegLocator.Find(),
            ExtractVideoStill = false,
        };

        var progress = new List<ExtractionProgress>();
        var result = await new ExtractionService().ExtractAsync(request, progress.Add);

        Assert.True(result.Success, result.ErrorMessage + Environment.NewLine + result.Log);
        var video = Assert.Single(result.Files, f => f.Category == OutputCategory.Video);
        Assert.EndsWith(".mov", video.Name, StringComparison.OrdinalIgnoreCase);
        Assert.True(File.Exists(video.FullPath));
        Assert.DoesNotContain(result.Files, f => f.Name.EndsWith("_still.jpg", StringComparison.OrdinalIgnoreCase));
        Assert.False(File.Exists(Path.Combine(Path.GetDirectoryName(video.FullPath)!, Path.GetFileNameWithoutExtension(video.Name) + "_still.jpg")));
        Assert.Null(VideoTextureProcessor.FindPoster(video.FullPath));
        Assert.Empty(result.Warnings);
        Assert.Contains("已关闭静帧截取", result.Log);
        Assert.DoesNotContain(progress, p => p.Status.Contains("截取静态帧", StringComparison.Ordinal));
    }

    private static byte[] CreateQuickTimePayload()
    {
        // 结构：[4 字节盒大小][ftyp][主品牌 qt  ][4 字节次版本][兼容品牌 qt  ][mdat ...]
        var payload = new byte[40];
        BinaryPrimitives.WriteUInt32BigEndian(payload.AsSpan(0, 4), (uint)payload.Length);
        Encoding.ASCII.GetBytes("ftyp").CopyTo(payload, 4);
        Encoding.ASCII.GetBytes("qt  ").CopyTo(payload, 8);
        Encoding.ASCII.GetBytes("qt  ").CopyTo(payload, 16);
        Encoding.ASCII.GetBytes("mdat").CopyTo(payload, 20);
        return payload;
    }

    private static byte[] CreateVideoTex(byte[] payload)
    {
        var data = new byte[0x5B + payload.Length];
        Encoding.ASCII.GetBytes("TEXV0005").CopyTo(data, 0);
        data[8] = 0;
        Encoding.ASCII.GetBytes("TEXI0001").CopyTo(data, 9);
        data[17] = 0;
        data[0x16] = 0x22; // 视频贴图标记
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(0x1A, 4), 3840);
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(0x1E, 4), 2160);
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(0x22, 4), 3840);
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(0x26, 4), 2160);
        Encoding.ASCII.GetBytes("TEXB0004").CopyTo(data, 0x2E);
        data[0x36] = 0;
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(0x57, 4), (uint)payload.Length);
        payload.CopyTo(data, 0x5B);
        return data;
    }
}
