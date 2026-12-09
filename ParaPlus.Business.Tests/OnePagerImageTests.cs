using System.Net;
using ParaPlus.Business.Presentations;
using SkiaSharp;
using Xunit;

namespace ParaPlus.Business.Tests;

public sealed class OnePagerImageTests
{
    [Fact]
    public async Task ShortNetworkReads_PreservePixelsAtTheBottomOfTheIllustration()
    {
        byte[] png = MakeIllustration();
        using var client = new HttpClient(new ImageHandler(png));

        var image = await OnePagerImage.DownloadAsync(client, "https://example.invalid/figure.png");

        Assert.Equal(128, image.Width);
        Assert.Equal(128, image.Height);
        using var original = SKBitmap.Decode(png);
        using var embedded = SKBitmap.Decode(image.Png);
        Assert.Equal(original.GetPixel(127, 127), embedded.GetPixel(127, 127));
        Assert.Equal(original.Bytes, embedded.Bytes);
    }

    [Fact]
    public async Task TruncatedResponse_IsRejectedEvenWhenItsImageHeaderIsReadable()
    {
        byte[] png = MakeIllustration();
        using var client = new HttpClient(new ImageHandler(png[..(png.Length / 2)]));

        var error = await Assert.ThrowsAsync<InvalidDataException>(
            () => OnePagerImage.DownloadAsync(client, "https://example.invalid/figure.png"));

        Assert.Contains("could not read all pixels", error.Message);
    }

    private static byte[] MakeIllustration()
    {
        using var bitmap = new SKBitmap(128, 128);
        var random = new Random(3);
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                bitmap.SetPixel(x, y, new SKColor((byte)random.Next(256), (byte)random.Next(256), (byte)random.Next(256)));
            }
        }

        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    private sealed class ImageHandler(byte[] bytes) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StreamContent(new ShortReadStream(bytes))
            });
    }

    private sealed class ShortReadStream(byte[] bytes) : MemoryStream(bytes, writable: false)
    {
        public override bool CanSeek => false;

        public override int Read(byte[] buffer, int offset, int count) =>
            base.Read(buffer, offset, Math.Min(count, 19));

        public override int Read(Span<byte> buffer) => base.Read(buffer[..Math.Min(buffer.Length, 19)]);

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            base.ReadAsync(buffer, offset, Math.Min(count, 19), cancellationToken);

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            base.ReadAsync(buffer[..Math.Min(buffer.Length, 19)], cancellationToken);

        public override Task CopyToAsync(Stream destination, int bufferSize, CancellationToken cancellationToken) =>
            CopyInChunksAsync(destination, cancellationToken);

        private async Task CopyInChunksAsync(Stream destination, CancellationToken cancellationToken)
        {
            byte[] buffer = new byte[19];
            int count;
            while ((count = await ReadAsync(buffer.AsMemory(), cancellationToken)) > 0)
            {
                await destination.WriteAsync(buffer.AsMemory(0, count), cancellationToken);
            }
        }
    }
}
