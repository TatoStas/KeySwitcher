using KeySwitcher.Core.Models;

namespace KeySwitcher.Core.Language;

public sealed class LanguageModel
{
    public LanguageCode Language { get; }
    public IReadOnlyDictionary<string, float> Words { get; }
    public IReadOnlyDictionary<string, float> FoldedWords { get; }
    public IReadOnlyDictionary<string, float> Trigrams { get; }
    public float UnknownTrigramLogProb { get; }

    public LanguageModel(
        LanguageCode language,
        Dictionary<string, float> words,
        Dictionary<string, float> foldedWords,
        Dictionary<string, float> trigrams,
        float unknownTrigramLogProb)
    {
        Language = language;
        Words = words;
        FoldedWords = foldedWords;
        Trigrams = trigrams;
        UnknownTrigramLogProb = unknownTrigramLogProb;
    }

    public bool TryGetWordZipf(string lowerWord, out float zipf, out bool isFolded)
    {
        if (Words.TryGetValue(lowerWord, out zipf))
        {
            isFolded = false;
            return true;
        }

        if (FoldedWords.Count > 0 && FoldedWords.TryGetValue(lowerWord, out zipf))
        {
            isFolded = true;
            return true;
        }

        zipf = 0f;
        isFolded = false;
        return false;
    }

    /// <summary>
    /// Computes average character-trigram log-probability for a lowercase word.
    /// Higher (less negative) means better fit to the language's phonotactics.
    /// </summary>
    public float ScoreTrigrams(string lowerWord)
    {
        if (string.IsNullOrEmpty(lowerWord))
            return UnknownTrigramLogProb;

        string padded = $"^{lowerWord}$";
        if (padded.Length < 3)
            return UnknownTrigramLogProb;

        double sum = 0.0;
        int count = padded.Length - 2;
        for (int i = 0; i < count; i++)
        {
            string tri = padded.Substring(i, 3);
            sum += Trigrams.TryGetValue(tri, out float lp) ? lp : UnknownTrigramLogProb;
        }

        return (float)(sum / count);
    }
}
