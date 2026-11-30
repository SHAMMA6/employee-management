using System.Text;
using EmployeeManagement.Application.Abstractions;
using EmployeeManagement.Application.Employees;
using EmployeeManagement.Application.Options;
using EmployeeManagement.Infrastructure.Files;
using EmployeeManagement.Infrastructure.Persistence.Queries;
using EmployeeManagement.Tests.Samples;
using FluentAssertions;

namespace EmployeeManagement.Tests.Unit.Infrastructure;

/// <summary>Spec §12 "Invalid signature files are rejected" (PLAN §10.1) plus storage-key and sort-whitelist guards.</summary>
public sealed class SignatureFileTests
{
    private readonly SkiaImageProcessor _processor = new();

    [Fact]
    public void ValidPng_IsAcceptedAndReEncodedAsPng()
    {
        var result = _processor.ToSafePng(TestImages.Png(), 2000, 2000);

        result.IsValid.Should().BeTrue();
        TestImages.IsPng(result.Png!).Should().BeTrue();
    }

    [Fact]
    public void ValidJpeg_IsAcceptedAndConvertedToPng()
    {
        var result = _processor.ToSafePng(TestImages.Jpeg(), 2000, 2000);

        result.IsValid.Should().BeTrue();
        TestImages.IsPng(result.Png!).Should().BeTrue();
    }

    [Fact]
    public void TextFileRenamedToPng_IsRejected()
    {
        _processor.ToSafePng(TestImages.TextFile(), 2000, 2000).Rejection.Should().Be(ImageRejection.UnsupportedFormat);
    }

    [Fact]
    public void CorruptPng_IsRejected()
    {
        _processor.ToSafePng(TestImages.CorruptPng(), 2000, 2000).IsValid.Should().BeFalse();
    }

    [Fact]
    public void Gif_IsRejected()
    {
        _processor.ToSafePng(Encoding.ASCII.GetBytes("GIF89a......"), 2000, 2000).Rejection.Should().Be(ImageRejection.UnsupportedFormat);
    }

    [Theory]
    [InlineData(2001, 100)]
    [InlineData(100, 2001)]
    public void ImageOverPixelLimit_IsRejectedBeforeDecoding(int width, int height)
    {
        _processor.ToSafePng(TestImages.Png(width, height), 2000, 2000).Rejection.Should().Be(ImageRejection.DimensionsTooLarge);
    }

    [Fact]
    public void PolyglotPng_LosesTheAppendedPayloadWhenReEncoded()
    {
        var result = _processor.ToSafePng(TestImages.PolyglotPng(), 2000, 2000);

        result.IsValid.Should().BeTrue();
        Encoding.Latin1.GetString(result.Png!).Should().NotContain(TestImages.PolyglotPayload);
    }

    [Theory]
    [InlineData("0123456789abcdef0123456789abcdef.png", true)]
    [InlineData("../../appsettings.json", false)]
    [InlineData("..\\secrets.png", false)]
    [InlineData("0123456789ABCDEF0123456789ABCDEF.png", false)]
    [InlineData("0123456789abcdef0123456789abcdef.png/../x", false)]
    [InlineData("", false)]
    public void StorageKey_OnlyRandomPngNamesAreAccepted(string key, bool expected)
    {
        LocalFileStorage.IsValidKey(key).Should().Be(expected);
    }

    [Fact]
    public async Task Storage_SaveReadDelete_RoundTripsWithRandomNames()
    {
        var root = Path.Combine(Path.GetTempPath(), $"ems-storage-{Guid.NewGuid():N}");
        try
        {
            IFileStorage storage = new LocalFileStorage(Microsoft.Extensions.Options.Options.Create(new SignatureOptions { StoragePath = root }), AppContext.BaseDirectory);

            var key = await storage.SavePngAsync([1, 2, 3], CancellationToken.None);
            var other = await storage.SavePngAsync([1, 2, 3], CancellationToken.None);

            key.Should().MatchRegex("^[a-f0-9]{32}\\.png$").And.NotBe(other);
            (await storage.ReadAsync(key, CancellationToken.None)).Should().Equal(1, 2, 3);
            (await storage.ReadAsync("../" + key, CancellationToken.None)).Should().BeNull();
            await storage.DeleteAsync(key, CancellationToken.None);
            (await storage.ReadAsync(key, CancellationToken.None)).Should().BeNull();
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void EverySortKeyInTheWhitelist_HasAnOrderingExpression()
    {
        var rows = new[]
        {
            new EmployeeRow { Id = Guid.NewGuid(), LastName = "B", FirstName = "A" },
            new EmployeeRow { Id = Guid.NewGuid(), LastName = "A", FirstName = "B" },
        }.AsQueryable();

        foreach (var key in EmployeeSort.Fields)
        {
            var act = () => EmployeeQueries.ApplySort(rows, key, descending: false).ToList();
            act.Should().NotThrow($"'{key}' is whitelisted");
        }

        var unknown = () => EmployeeQueries.ApplySort(rows, "passwordHash", descending: false).ToList();
        unknown.Should().Throw<ArgumentOutOfRangeException>();
    }
}
