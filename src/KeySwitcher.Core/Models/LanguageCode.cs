namespace KeySwitcher.Core.Models;

public enum LanguageCode
{
    Unknown = 0,
    En = 1,
    Ru = 2,
    Uk = 3,
    Pl = 4
}

public static class LanguageCodeExtensions
{
    public static LanguageCode FromHkl(nint hkl)
    {
        // Low 16 bits = LANGID; low 10 bits = primary language ID.
        int primaryLangId = (int)(hkl & 0x3FF);
        return primaryLangId switch
        {
            0x09 => LanguageCode.En,
            0x19 => LanguageCode.Ru,
            0x22 => LanguageCode.Uk,
            0x15 => LanguageCode.Pl,
            _ => LanguageCode.Unknown
        };
    }

    public static bool IsCyrillic(this LanguageCode lang) =>
        lang is LanguageCode.Ru or LanguageCode.Uk;

    public static bool IsLatin(this LanguageCode lang) =>
        lang is LanguageCode.En or LanguageCode.Pl;

    public static string ShortCode(this LanguageCode lang) => lang switch
    {
        LanguageCode.En => "EN",
        LanguageCode.Ru => "RU",
        LanguageCode.Uk => "UK",
        LanguageCode.Pl => "PL",
        _ => "??"
    };

    public static string DisplayName(this LanguageCode lang) => lang switch
    {
        LanguageCode.En => "English",
        LanguageCode.Ru => "Русский",
        LanguageCode.Uk => "Українська",
        LanguageCode.Pl => "Polski",
        _ => "Unknown"
    };
}
