using UnityEngine;

/// <summary>
/// The twelve forms of each Ka Kha letter (ka, kaa, ki, kii ... kah). TextMesh Pro does not shape Devanagari by
/// default, so each letter has one picture sheet at Resources/Barakhari/[item key] with the forms drawn in reading order.
/// </summary>
public static class Barakhari
{
    public const int Columns = 4;
    public const int Rows = 3;
    public const int Count = Columns * Rows;
    public const float CellAspect = 320f / 280f;
    private const string KeyPrefix = "KaKha_";

    private static readonly string[] Consonants =
    {
        "k", "kh", "g", "gh", "ng", "ch", "chh", "j", "jh", "ny", "t", "th", "d", "dh", "n", "t", "th", "d",
        "dh", "n", "p", "ph", "b", "bh", "m", "y", "r", "l", "w", "sh", "sh", "s", "h", "ksh", "tr", "gy"
    };

    // The same spellings as the Nepali vowel assets.
    private static readonly string[] Vowels = { "a", "aa", "i", "ii", "u", "uu", "e", "ai", "o", "au", "am", "ah" };

    public static Texture2D LoadSheet(string key) => Resources.Load<Texture2D>("Barakhari/" + key);

    /// <summary>Where a form sits in its sheet. Forms run left to right from the top, texture rows run from the bottom.</summary>
    public static Rect Cell(int form) => new Rect(
        form % Columns / (float)Columns, (Rows - 1 - form / Columns) / (float)Rows, 1f / Columns, 1f / Rows);

    /// <summary>English spelling, such as "ki" for form 2 of "KaKha_1". Empty for an unknown letter.</summary>
    public static string Spelling(string key, int form)
    {
        if (key == null || !key.StartsWith(KeyPrefix) || !int.TryParse(key.Substring(KeyPrefix.Length), out int number) ||
            number < 1 || number > Consonants.Length) return "";
        return Consonants[number - 1] + Vowels[form];
    }
}
