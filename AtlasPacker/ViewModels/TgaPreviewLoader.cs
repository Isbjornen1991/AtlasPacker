using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using AtlasCore;

namespace AtlasPacker.ViewModels;

internal static class TgaPreviewLoader
{
    private const int HeaderSize = 18;
    private const int MaximumPixels = 16_777_216;

    public static (BitmapSource Preview, int Width, int Height, TexturePixelBuffer Pixels) Load(string path)
    {
        var data = File.ReadAllBytes(path);
        if (data.Length < HeaderSize)
        {
            throw new FileFormatException("The TGA file is shorter than its header.");
        }

        var colorMapType = data[1];
        var imageType = data[2];
        var width = data[12] | (data[13] << 8);
        var height = data[14] | (data[15] << 8);
        var bitsPerPixel = data[16];
        var descriptor = data[17];

        if (colorMapType != 0)
        {
            throw new NotSupportedException("Color-mapped TGA images are not supported.");
        }

        var isGrayscale = imageType is 3 or 11;
        var isRunLengthEncoded = imageType is 10 or 11;
        if (imageType is not (2 or 3 or 10 or 11))
        {
            throw new NotSupportedException($"TGA image type {imageType} is not supported.");
        }

        if (width <= 0 || height <= 0 || (long)width * height > MaximumPixels)
        {
            throw new NotSupportedException("TGA dimensions are invalid or exceed the preview size limit.");
        }

        if (isGrayscale ? bitsPerPixel != 8 : bitsPerPixel is not (16 or 24 or 32))
        {
            throw new NotSupportedException($"{bitsPerPixel}-bit TGA pixels are not supported.");
        }

        var bytesPerPixel = bitsPerPixel / 8;
        var pixelCount = width * height;
        var pixelDataOffset = HeaderSize + data[0];
        if (pixelDataOffset > data.Length)
        {
            throw new FileFormatException("The TGA image data starts beyond the end of the file.");
        }

        var pixels = new byte[pixelCount * 4];
        var inputOffset = pixelDataOffset;
        var pixelIndex = 0;

        while (pixelIndex < pixelCount)
        {
            var packetCount = 1;
            var isRunPacket = false;
            if (isRunLengthEncoded)
            {
                EnsureAvailable(data, inputOffset, 1);
                var packetHeader = data[inputOffset++];
                packetCount = (packetHeader & 0x7F) + 1;
                isRunPacket = (packetHeader & 0x80) != 0;
                if (packetCount > pixelCount - pixelIndex)
                {
                    throw new FileFormatException("A TGA RLE packet exceeds the declared image dimensions.");
                }
            }

            if (isRunPacket)
            {
                EnsureAvailable(data, inputOffset, bytesPerPixel);
                for (var index = 0; index < packetCount; index++)
                {
                    WritePixel(data, inputOffset, pixels, pixelIndex++, bytesPerPixel, isGrayscale, descriptor);
                }

                inputOffset += bytesPerPixel;
            }
            else
            {
                EnsureAvailable(data, inputOffset, packetCount * bytesPerPixel);
                for (var index = 0; index < packetCount; index++)
                {
                    WritePixel(data, inputOffset, pixels, pixelIndex++, bytesPerPixel, isGrayscale, descriptor);
                    inputOffset += bytesPerPixel;
                }
            }
        }

        var topOrigin = (descriptor & 0x20) != 0;
        var rightOrigin = (descriptor & 0x10) != 0;
        if (!topOrigin || rightOrigin)
        {
            var normalized = new byte[pixels.Length];
            for (var sourceIndex = 0; sourceIndex < pixelCount; sourceIndex++)
            {
                var sourceX = sourceIndex % width;
                var sourceY = sourceIndex / width;
                var targetX = rightOrigin ? width - 1 - sourceX : sourceX;
                var targetY = topOrigin ? sourceY : height - 1 - sourceY;
                Buffer.BlockCopy(pixels, sourceIndex * 4, normalized, ((targetY * width) + targetX) * 4, 4);
            }

            pixels = normalized;
        }

        var rgbaPixels = new byte[pixels.Length];
        for (var offset = 0; offset < pixels.Length; offset += 4)
        {
            rgbaPixels[offset] = pixels[offset + 2];
            rgbaPixels[offset + 1] = pixels[offset + 1];
            rgbaPixels[offset + 2] = pixels[offset];
            rgbaPixels[offset + 3] = pixels[offset + 3];
        }

        var bitmap = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, width * 4);
        bitmap.Freeze();
        return (CreatePreview(bitmap), width, height, new TexturePixelBuffer(width, height, rgbaPixels));
    }

    private static void WritePixel(
        byte[] source,
        int sourceOffset,
        byte[] destination,
        int pixelIndex,
        int bytesPerPixel,
        bool isGrayscale,
        byte descriptor)
    {
        var destinationOffset = pixelIndex * 4;
        if (isGrayscale)
        {
            var value = source[sourceOffset];
            destination[destinationOffset] = value;
            destination[destinationOffset + 1] = value;
            destination[destinationOffset + 2] = value;
            destination[destinationOffset + 3] = byte.MaxValue;
            return;
        }

        if (bytesPerPixel == 2)
        {
            var value = (ushort)(source[sourceOffset] | (source[sourceOffset + 1] << 8));
            destination[destinationOffset] = ExpandFiveBits(value & 0x1F);
            destination[destinationOffset + 1] = ExpandFiveBits((value >> 5) & 0x1F);
            destination[destinationOffset + 2] = ExpandFiveBits((value >> 10) & 0x1F);
            destination[destinationOffset + 3] = (descriptor & 0x0F) > 0 && (value & 0x8000) == 0
                ? byte.MinValue
                : byte.MaxValue;
            return;
        }

        destination[destinationOffset] = source[sourceOffset];
        destination[destinationOffset + 1] = source[sourceOffset + 1];
        destination[destinationOffset + 2] = source[sourceOffset + 2];
        destination[destinationOffset + 3] = bytesPerPixel == 4 && (descriptor & 0x0F) > 0
            ? source[sourceOffset + 3]
            : byte.MaxValue;
    }

    private static byte ExpandFiveBits(int value) => (byte)((value << 3) | (value >> 2));

    private static void EnsureAvailable(byte[] data, int offset, int count)
    {
        if (count < 0 || offset < 0 || offset > data.Length - count)
        {
            throw new FileFormatException("The TGA image data is truncated.");
        }
    }

    private static BitmapSource CreatePreview(BitmapSource source)
    {
        const int maximumPreviewDimension = 256;
        var scale = Math.Min(1.0, (double)maximumPreviewDimension / Math.Max(source.PixelWidth, source.PixelHeight));
        var preview = new TransformedBitmap(source, new ScaleTransform(scale, scale));
        preview.Freeze();
        return preview;
    }
}
