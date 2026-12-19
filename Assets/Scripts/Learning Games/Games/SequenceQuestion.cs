using System;
using System.Collections.Generic;

public enum SequencePrompt { Before, After, Between }

/// <summary>Creates a contiguous sequence with one gap and two distinct distractors.</summary>
public sealed class SequenceQuestion
{
    public const int MinimumItems = 5;
    public int First { get; }
    public int Slots { get; }
    public int Answer { get; }
    public IReadOnlyList<int> Options { get; }

    public SequenceQuestion(int count, SequencePrompt prompt, int previous, Func<int, int, int> range)
    {
        if (count < MinimumItems) throw new ArgumentOutOfRangeException(nameof(count));
        Slots = prompt == SequencePrompt.Between ? 3 : 2;
        int starts = count - Slots + 1;
        int first = range(0, starts);
        First = first == previous ? (first + 1) % starts : first;
        Answer = prompt == SequencePrompt.Before ? First : First + 1;

        var options = new List<int>();
        for (int i = 0; i < count; i++)
            if (i < First || i >= First + Slots) options.Add(i);
        Shuffle(options, range);
        options.RemoveRange(2, options.Count - 2);
        options.Add(Answer);
        Shuffle(options, range);
        Options = options.AsReadOnly();
    }

    private static void Shuffle(List<int> values, Func<int, int, int> range)
    {
        for (int i = values.Count - 1; i > 0; i--)
        {
            int j = range(0, i + 1);
            (values[i], values[j]) = (values[j], values[i]);
        }
    }
}
