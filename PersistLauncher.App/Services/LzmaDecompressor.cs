namespace PersistLauncher.Services;

public static class LzmaDecompressor
{
    public static async Task DecompressAsync(string packedPath, string outPath, CancellationToken ct)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);

        await using var input = new FileStream(packedPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        await using var output = new FileStream(outPath, FileMode.Create, FileAccess.Write, FileShare.Read);

        // LZMA SDK format: [5 bytes props][8 bytes uncompressed size][data...]
        byte[] props = new byte[5];
        if (await input.ReadAsync(props, ct) != 5) throw new InvalidDataException("LZMA: Missing props");

        byte[] sizeBytes = new byte[8];
        if (await input.ReadAsync(sizeBytes, ct) != 8) throw new InvalidDataException("LZMA: Missing size");

        long outSize = BitConverter.ToInt64(sizeBytes, 0);

        var decoder = new SevenZip.Compression.LZMA.Decoder();
        decoder.SetDecoderProperties(props);

        decoder.Code(input, output, input.Length - input.Position, outSize, null);
    }
}
