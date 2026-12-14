#!/usr/bin/env python3
"""
Builds compact gzipped dictionary + character trigram models for EN, RU, UK, PL
using wordfreq frequency lists.
Output format (.dat.gz, UTF-8 text sections):
  [TRIGRAMS]
  <trigram>\t<log_prob>
  ...
  [WORDS]
  <word>\t<zipf_x100>
  ...
  [FOLDED]  (PL only: ASCII-folded forms mapped to best zipf_x100)
  <folded_word>\t<zipf_x100>
"""

import gzip
import math
import os
import re
from collections import Counter
from pathlib import Path
from wordfreq import top_n_list, zipf_frequency

OUT_DIR = Path(__file__).resolve().parent.parent / "src" / "KeySwitcher.Core" / "Language" / "Assets"

ALPHABETS = {
    "en": re.compile(r"^[a-z]{2,32}$"),
    "ru": re.compile(r"^[а-яё]{2,32}$"),
    "uk": re.compile(r"^[а-щьюяєіїґ]+(?:'[а-щьюяєіїґ]+)?$"),
    "pl": re.compile(r"^[a-ząćęłńóśźż]{2,32}$"),
}

# Important 1-letter valid words so single-letter words aren't misclassified
SINGLE_LETTER_WORDS = {
    "en": {"a": 7.0, "i": 7.0},
    "ru": {"я": 6.5, "в": 7.0, "и": 7.0, "к": 6.3, "о": 6.3, "с": 6.7, "у": 6.3, "а": 6.5},
    "uk": {"я": 6.5, "в": 7.0, "і": 7.0, "й": 6.0, "з": 6.7, "у": 6.5, "о": 6.0, "а": 6.3},
    "pl": {"i": 7.0, "w": 7.0, "z": 6.9, "a": 6.5, "o": 6.4, "u": 6.0},
}

PL_FOLD_MAP = str.maketrans("ąćęłńóśźż", "acelnoszz")


def is_cross_language_loan_noise(word: str, lang: str, z: float) -> bool:
    """
    Filters web-corpus contamination (e.g. 'привет' in UK corpus, 'the'/'hello' in PL corpus,
    or 'tak'/'nie' in EN corpus) while keeping genuinely shared words like 'мама', 'to', 'on'.
    """
    if lang == "uk":
        return zipf_frequency(word, "ru") - z >= 1.15
    if lang == "ru":
        return zipf_frequency(word, "uk") - z >= 1.15
    if lang == "pl" and len(word) >= 3:
        return zipf_frequency(word, "en") - z >= 0.65
    if lang == "en" and len(word) >= 3:
        return zipf_frequency(word, "pl") - z >= 1.15
    return False


def build_language(lang: str, max_words: int = 60000) -> None:
    pattern = ALPHABETS[lang]
    raw_words = top_n_list(lang, max_words * 2)

    words: dict[str, float] = {}
    for w in raw_words:
        w = w.lower().strip()
        if len(w) > 32:
            continue
        if pattern.match(w):
            z = zipf_frequency(w, lang)
            if z < 1.5 or w in words:
                continue
            if is_cross_language_loan_noise(w, lang, z):
                continue
            words[w] = z
            if len(words) >= max_words:
                break

    for w, z in SINGLE_LETTER_WORDS[lang].items():
        words[w] = max(words.get(w, 0.0), z)

    # Build frequency-weighted character trigram counts
    trigram_counts: Counter[str] = Counter()
    total_trigrams = 0.0

    for w, z in words.items():
        # Weight by ~ 10^(zipf - 2) capped so top words shape distribution without completely drowning mid-freq
        weight = min(10000.0, max(1.0, 10.0 ** (z - 2.0)))
        padded = f"^{w}$"
        if len(padded) < 3:
            continue
        for i in range(len(padded) - 2):
            tri = padded[i : i + 3]
            trigram_counts[tri] += weight
            total_trigrams += weight

    # Keep top trigrams covering >99.9% mass to keep file tiny & fast
    vocab_size = max(1, len(trigram_counts))
    # Add-k smoothing baseline stored as __UNK__
    unk_log_prob = math.log(0.1 / (total_trigrams + 0.1 * vocab_size))

    lines = ["[META]", f"UNK\t{unk_log_prob:.4f}", "[TRIGRAMS]"]
    for tri, cnt in trigram_counts.most_common(12000):
        prob = (cnt + 0.1) / (total_trigrams + 0.1 * vocab_size)
        lines.append(f"{tri}\t{math.log(prob):.4f}")

    lines.append("[WORDS]")
    for w, z in sorted(words.items()):
        lines.append(f"{w}\t{int(round(z * 100))}")

    if lang == "pl":
        folded: dict[str, float] = {}
        for w, z in words.items():
            fw = w.translate(PL_FOLD_MAP)
            if fw != w and fw not in words:
                if z > folded.get(fw, 0.0):
                    folded[fw] = z
        lines.append("[FOLDED]")
        for fw, z in sorted(folded.items()):
            lines.append(f"{fw}\t{int(round(z * 100))}")

    OUT_DIR.mkdir(parents=True, exist_ok=True)
    out_path = OUT_DIR / f"{lang}.dat.gz"
    content = "\n".join(lines).encode("utf-8")
    with gzip.open(out_path, "wb", compresslevel=9) as f:
        f.write(content)
    print(f"{lang}: {len(words)} words, {min(12000, len(trigram_counts))} trigrams -> {out_path.name} ({out_path.stat().st_size // 1024} KB)")


def main() -> None:
    for lang in ("en", "ru", "uk", "pl"):
        build_language(lang)


if __name__ == "__main__":
    main()
