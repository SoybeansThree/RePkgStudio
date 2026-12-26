using RePkgStudio.Core.Models;
using RePkgStudio.Core.Services;
using Xunit;

namespace RePkgStudio.Core.Tests;

public class OutputClassifierTests
{
    [Theory]
    [InlineData("materials/RainyRoad.png", OutputCategory.Images)]
    [InlineData("RainyRoad.png", OutputCategory.Images)]
    [InlineData("scene.json", OutputCategory.Scene)]
    [InlineData("materials/rain.json", OutputCategory.Materials)]
    [InlineData("models/rain.json", OutputCategory.Models)]
    [InlineData("shaders/water.frag", OutputCategory.Shaders)]
    [InlineData("effects/water/effect.json", OutputCategory.Particles)]
    [InlineData("particles/preset.json", OutputCategory.Particles)]
    [InlineData("materials/RainyRoad.tex", OutputCategory.RawTextures)]
    [InlineData("materials/RainyRoad.tex-json", OutputCategory.RawTextures)]
    [InlineData("materials/背景.tex", OutputCategory.RawTextures)]
    [InlineData("materials/背景.mov", OutputCategory.Video)]
    [InlineData("materials/背景.mp4", OutputCategory.Video)]
    [InlineData("materials/背景.webm", OutputCategory.Video)]
    [InlineData("materials/RainyRoad.unknown", OutputCategory.Materials)]
    [InlineData("readme.txt", OutputCategory.Other)]
    public void Classify_MapsFilesToExpectedCategory(string relativePath, OutputCategory expected)
    {
        Assert.Equal(expected, OutputClassifier.Classify(relativePath));
    }

    [Fact]
    public void CollectFiles_SkipsManifest_AndPicksLikelyCoverAsMainImage()
    {
        using var temp = new TestPaths();
        Directory.CreateDirectory(temp.Combine("materials"));
        File.WriteAllText(temp.Combine("preview.png"), "not-a-real-png");
        File.WriteAllText(temp.Combine("materials", "big.png"), "not-a-real-png");
        File.WriteAllText(temp.Combine("scene.json"), "{}");
        File.WriteAllText(temp.Combine(OutputManifest.FileName), "{}");

        var files = OutputClassifier.CollectFiles(temp.Root);

        Assert.Equal(3, files.Count);
        Assert.DoesNotContain(files, f => f.Name == OutputManifest.FileName);
        var main = OutputClassifier.SelectMainImage(files);
        Assert.NotNull(main);
        Assert.Equal("preview.png", main!.Name);
        Assert.Equal(OutputCategory.Scene, files.Single(f => f.Name == "scene.json").Category);
    }
}
