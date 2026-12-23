namespace HistoryGen.Core.Schema;

/// <summary>A database value: a whole number, a text, or nothing. There are no decimals in a world.</summary>
public readonly record struct DbValue
{
    private readonly long _number;

    private DbValue(long number, string? text, bool isNull) => (_number, Text, IsNull) = (number, text, isNull);

    public static DbValue Null { get; } = new(0, null, true);

    public bool IsNull { get; }

    /// <summary>The text, or null if this is a number or nothing.</summary>
    public string? Text { get; }

    public long Number => IsNull || Text is not null
        ? throw new InvalidOperationException("This value is not a number.")
        : _number;

    public static implicit operator DbValue(long number) => new(number, null, false);

    public static implicit operator DbValue(string? text) => new(0, text, text is null);
}
