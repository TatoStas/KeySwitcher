using System.Globalization;
using System.IO.Compression;
using System.Reflection;
using KeySwitcher.Core.Models;

namespace KeySwitcher.Core.Language;

public static class LanguageDataLoader
{
    public static IReadOnlyDictionary<LanguageCode, LanguageModel> LoadEmbeddedModels()
    {
        var assembly = Assembly.GetExecutingAssembly();
        var models = new Dictionary<LanguageCode, LanguageModel>();

        foreach (var (lang, fileName) in new[]
        {
            (LanguageCode.En, "en.dat.gz"),
            (LanguageCode.Ru, "ru.dat.gz"),
            (LanguageCode.Uk, "uk.dat.gz"),
            (LanguageCode.Pl, "pl.dat.gz")
        })
        {
            string? resourceName = assembly.GetManifestResourceNames()
                .FirstOrDefault(n => n.EndsWith(fileName, StringComparison.OrdinalIgnoreCase));

            if (resourceName is null)
                throw new InvalidOperationException($"Missing embedded language resource: {fileName}");

            using Stream? rawStream = assembly.GetManifestResourceStream(resourceName)
                ?? throw new InvalidOperationException($"Cannot open embedded resource: {resourceName}");
            using var gzip = new GZipStream(rawStream, CompressionMode.Decompress);
            using var reader = new StreamReader(gzip);

            models[lang] = ParseModel(lang, reader);
        }

        return models;
    }

    public static LanguageModel ParseModel(LanguageCode lang, TextReader reader)
    {
        var words = new Dictionary<string, float>(StringComparer.Ordinal);
        var foldedWords = new Dictionary<string, float>(StringComparer.Ordinal);
        var trigrams = new Dictionary<string, float>(StringComparer.Ordinal);
        float unkLogProb = -12.0f;

        string section = string.Empty;
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            if (line.Length == 0) continue;
            if (line[0] == '[' && line[^1] == ']')
            {
                section = line;
                continue;
            }

            int tab = line.IndexOf('\t');
            if (tab <= 0) continue;

            string key = line[..tab];
            string val = line[(tab + 1)..];

            switch (section)
            {
                case "[META]":
                    if (key == "UNK" && float.TryParse(val, CultureInfo.InvariantCulture, out float u))
                        unkLogProb = u;
                    break;
                case "[TRIGRAMS]":
                    if (float.TryParse(val, CultureInfo.InvariantCulture, out float lp))
                        trigrams[key] = lp;
                    break;
                case "[WORDS]":
                    if (int.TryParse(val, CultureInfo.InvariantCulture, out int wz))
                        words[key] = wz / 100f;
                    break;
                case "[FOLDED]":
                    if (int.TryParse(val, CultureInfo.InvariantCulture, out int fz))
                        foldedWords[key] = fz / 100f;
                    break;
            }
        }

        CyrillicThreeLetterWords.EnsureWords(lang, words);
        return new LanguageModel(lang, words, foldedWords, trigrams, unkLogProb);
    }
}
