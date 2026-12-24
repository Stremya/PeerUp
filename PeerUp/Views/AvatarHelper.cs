using System;
using System.Collections.Concurrent;
using System.IO;
using Avalonia.Data.Converters;
using Avalonia.Media.Imaging;

namespace PeerUp.Views;

public static class AvatarHelper
{
    private static readonly ConcurrentDictionary<string, Bitmap> Cache = new(StringComparer.OrdinalIgnoreCase);

    public static readonly FuncValueConverter<string?, Bitmap?> PathToBitmapConverter =
        new(LoadBitmap);

    public static readonly FuncValueConverter<string?, bool> NoAvatarConverter =
        new(path => ResolveFullPath(path) == null);

    public static void EnsureAvatarDirectoryExists()
    {
        Directory.CreateDirectory(Path.Combine(Directory.GetCurrentDirectory(), "Assets", "Avatars"));
    }

    public static string? ResolveFullPath(string? avatarPath)
    {
        if (string.IsNullOrWhiteSpace(avatarPath))
            return null;

        string normalized = avatarPath.Trim()
            .Replace('/', Path.DirectorySeparatorChar)
            .Replace('\\', Path.DirectorySeparatorChar);

        if (Path.IsPathRooted(normalized))
            return File.Exists(normalized) ? normalized : null;

        string fromCwd = Path.Combine(Directory.GetCurrentDirectory(), normalized);
        if (File.Exists(fromCwd))
            return fromCwd;

        string fromBase = Path.Combine(AppContext.BaseDirectory, normalized);
        if (File.Exists(fromBase))
            return fromBase;

        return null;
    }

    public static Bitmap? LoadBitmap(string? avatarPath)
    {
        string? fullPath = ResolveFullPath(avatarPath);
        if (fullPath == null)
            return null;

        if (Cache.TryGetValue(fullPath, out var cached))
            return cached;

        try
        {
            byte[] bytes = File.ReadAllBytes(fullPath);
            using var ms = new MemoryStream(bytes);
            var bitmap = new Bitmap(ms);
            Cache[fullPath] = bitmap;
            return bitmap;
        }
        catch (Exception)
        {
            return null;
        }
    }
}