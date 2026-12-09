using SkiaSharp;

namespace ParaPlus.Business.Presentations;

internal sealed record OnePagerImage(byte[] Png, int Width, int Height)
{
    private static readonly HttpClient Client = new();

    public static OnePagerImage Download(string url, string reference)
    {
        try
        {
            return DownloadAsync(Client, url).GetAwaiter().GetResult();
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or InvalidDataException or OperationCanceledException)
        {
            throw new InvalidDataException($"Could not download a complete illustration for {reference}. {ex.Message}", ex);
        }
    }

    internal static async Task<OnePagerImage> DownloadAsync(HttpClient client, string url)
    {
        // A network stream can return short reads. Buffer the full response before decoding.
        byte[] bytes = await client.GetByteArrayAsync(url).ConfigureAwait(false);
        using var data = SKData.CreateCopy(bytes);
        using var codec = SKCodec.Create(data)
            ?? throw new InvalidDataException("The server response is not a supported image.");
        using var bitmap = new SKBitmap(new SKImageInfo(codec.Info.Width, codec.Info.Height));
        var result = codec.GetPixels(bitmap.Info, bitmap.GetPixels());
        if (result != SKCodecResult.Success)
        {
            throw new InvalidDataException($"The image decoder could not read all pixels ({result}).");
        }

        using var png = bitmap.Encode(SKEncodedImageFormat.Png, 100)
            ?? throw new InvalidDataException("The illustration could not be encoded as PNG.");
        return new OnePagerImage(png.ToArray(), bitmap.Width, bitmap.Height);
    }
}
