using System.Text;

namespace AirFryArena.Client.Services;

internal static class MusicLibrary
{
    private const string Prefix = "Music/";
    private static readonly System.Reflection.Assembly Assembly = typeof(MusicLibrary).Assembly;

    public static string[] GetTracks()
    {
        var tracks = Assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith(Prefix, StringComparison.Ordinal))
            .ToDictionary(Key, StringComparer.OrdinalIgnoreCase);

        // Внешний файл с тем же именем заменяет встроенный в списке.
        var folder = Path.Combine(AppContext.BaseDirectory, "Music");
        if (Directory.Exists(folder))
        {
            foreach (var file in Directory.EnumerateFiles(folder))
                if (Path.GetExtension(file).ToLowerInvariant() is ".mp3" or ".wav" or ".flac")
                    tracks[Key(file)] = file;
        }
        return tracks.Values.OrderBy(Key, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    private static string Key(string file) => Path.GetFileName(file).Normalize(NormalizationForm.FormC);

    // Miniaudio читает с диска. Извлекаем только выбранный трек в фоновом потоке.
    public static string GetPlaybackPath(string track)
    {
        if (Path.IsPathFullyQualified(track)) return track;

        using var source = Assembly.GetManifestResourceStream(track)
            ?? throw new FileNotFoundException("Встроенный трек не найден.", track);
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "AirFryArena", "Music", Assembly.ManifestModule.ModuleVersionId.ToString("N"));
        var path = Path.Combine(folder, Key(track));
        if (File.Exists(path) && new FileInfo(path).Length == source.Length) return path;

        Directory.CreateDirectory(folder);
        var temp = Path.Combine(folder, Path.GetRandomFileName());
        try
        {
            using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                source.CopyTo(output);
            File.Move(temp, path, overwrite: true);
        }
        catch (IOException) when (File.Exists(path) && new FileInfo(path).Length == source.Length)
        {
            // Второе окно игры успело извлечь тот же трек.
        }
        finally
        {
            File.Delete(temp);
        }
        return path;
    }
}
