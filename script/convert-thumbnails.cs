#:package Magick.NET-Q8-AnyCPU@15.1.2
#:property PublishAot=false

using ImageMagick;

const uint width = 512;
const uint height = 240;
const uint quality = 90;

if (args.Length != 2)
{
    Console.WriteLine("Usage: dotnet run convert-thumbnails.cs -- <pngFolderPath> <webpFolderPath>");
    return 1;
}

string[] files = Directory.GetFiles(args[0], "*.png");
Directory.CreateDirectory(args[1]);

ResourceLimits.Thread = 1;
Parallel.ForEach(files, file =>
{
    using MagickImage image = new(file);
    image.FilterType = FilterType.Lanczos;
    image.Resize(width, height);
    image.Quality = quality;
    image.Settings.SetDefine(MagickFormat.WebP, "method", "6");
    image.Write(Path.Combine(args[1], Path.GetFileNameWithoutExtension(file) + ".webp"), MagickFormat.WebP);
});

Console.WriteLine($"Converted {files.Length} thumbnails to {width}x{height} WebP");
return 0;
