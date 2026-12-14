using KeySwitcher.Core.Models;

namespace KeySwitcher.Core.Engine;

/// <summary>
/// Tracks the currently typed word and the most recently completed word
/// (for manual Pause conversion even right after pressing Space).
/// </summary>
public sealed class WordBuffer
{
    private const int MaxWordLength = 64;

    private readonly List<KeyStroke> _active = [];
    private readonly List<KeyStroke> _lastCompleted = [];
    private int _trailingSpacesAfterCompleted;

    public IReadOnlyList<KeyStroke> ActiveStrokes => _active;
    public int ActiveLength => _active.Count;

    public string ActiveText => string.Concat(_active.Select(k => k.ProducedText));
    public int ActiveProducedCharCount => _active.Sum(k => k.ProducedText.Length);

    public bool HasActive => _active.Count > 0;
    public bool HasLastCompleted => _lastCompleted.Count > 0;

    public void Append(KeyStroke stroke)
    {
        if (_active.Count >= MaxWordLength)
        {
            ClearAll();
            return;
        }

        // Typing a new word invalidates previous completed word
        _lastCompleted.Clear();
        _trailingSpacesAfterCompleted = 0;
        _active.Add(stroke);
    }

    public bool HandleBackspace()
    {
        if (_active.Count > 0)
        {
            _active.RemoveAt(_active.Count - 1);
            return true;
        }

        if (_trailingSpacesAfterCompleted > 0)
        {
            _trailingSpacesAfterCompleted--;
            if (_trailingSpacesAfterCompleted == 0 && _lastCompleted.Count > 0)
            {
                // Restore last completed word into active buffer so editing continues seamlessly
                _active.AddRange(_lastCompleted);
                _lastCompleted.Clear();
            }
            return true;
        }

        return false;
    }

    public void CommitOnSpace()
    {
        if (_active.Count > 0)
        {
            _lastCompleted.Clear();
            _lastCompleted.AddRange(_active);
            _active.Clear();
            _trailingSpacesAfterCompleted = 1;
        }
        else if (_lastCompleted.Count > 0)
        {
            // Multiple spaces: stop tracking completed word so Pause won't erase multiple spaces unpredictably
            _lastCompleted.Clear();
            _trailingSpacesAfterCompleted = 0;
        }
    }

    public void ClearAll()
    {
        _active.Clear();
        _lastCompleted.Clear();
        _trailingSpacesAfterCompleted = 0;
    }

    /// <summary>
    /// Returns the strokes and total character count (including trailing space if any)
    /// to replace for manual conversion, and keeps the strokes available for cyclic conversion.
    /// </summary>
    public bool TryGetConversionTarget(out IReadOnlyList<KeyStroke> strokes, out int charsToBackspace, out int trailingSpaces)
    {
        if (_active.Count > 0)
        {
            strokes = _active;
            charsToBackspace = _active.Sum(k => k.ProducedText.Length);
            trailingSpaces = 0;
            return charsToBackspace > 0;
        }

        if (_lastCompleted.Count > 0)
        {
            strokes = _lastCompleted;
            charsToBackspace = _lastCompleted.Sum(k => k.ProducedText.Length) + _trailingSpacesAfterCompleted;
            trailingSpaces = _trailingSpacesAfterCompleted;
            return charsToBackspace > 0;
        }

        strokes = [];
        charsToBackspace = 0;
        trailingSpaces = 0;
        return false;
    }

    public void UpdateProducedTexts(IReadOnlyList<string> newPerKeyTexts, bool wasActive)
    {
        var targetList = wasActive ? _active : _lastCompleted;
        if (targetList.Count != newPerKeyTexts.Count) return;

        for (int i = 0; i < targetList.Count; i++)
        {
            var old = targetList[i];
            targetList[i] = old with { ProducedText = newPerKeyTexts[i] };
        }
    }
}
