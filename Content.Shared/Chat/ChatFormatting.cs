using System;
using System.Collections.Generic;
using System.Text;
using Robust.Shared.Utility;

namespace Content.Shared.Chat;

/// <summary>
///     Palmtree: text styles supported by player-authored IC chat formatting.
/// </summary>
[Flags]
public enum ChatFormatStyle : byte
{
    None = 0,
    Bold = 1 << 0,
    Italic = 1 << 1,
}

/// <summary>
///     A run of chat text with a single combined style.
/// </summary>
public readonly record struct ChatFormatRun(string Text, ChatFormatStyle Style);

/// <summary>
///     Palmtree: parsed player chat text. <see cref="PlainText"/> has the formatting delimiters removed;
///     <see cref="Markup"/> contains only the safe tags emitted by <see cref="ChatFormatting"/>.
/// </summary>
public sealed class FormattedChatText
{
    public IReadOnlyList<ChatFormatRun> Runs { get; }
    public string PlainText { get; }
    public string Markup { get; }
    public bool HasFormatting { get; }

    public FormattedChatText(IReadOnlyList<ChatFormatRun> runs)
    {
        Runs = runs;

        var plain = new StringBuilder();
        var hasFormatting = false;
        foreach (var run in runs)
        {
            plain.Append(run.Text);
            if (run.Style != ChatFormatStyle.None)
                hasFormatting = true;
        }

        PlainText = plain.ToString();
        Markup = ChatFormatting.Render(runs);
        HasFormatting = hasFormatting;
    }

    public static FormattedChatText FromPlain(string text)
    {
        if (string.IsNullOrEmpty(text))
            return new FormattedChatText(Array.Empty<ChatFormatRun>());

        return new FormattedChatText(new[] { new ChatFormatRun(text, ChatFormatStyle.None) });
    }
}

/// <summary>
///     Palmtree: parses the small IC chat formatting syntax:
///     <c>+bold+</c> and <c>|italic|</c>, with backslash escapes for literal delimiters.
/// </summary>
/// <remarks>
///     Delimiters only match at word boundaries. An opening delimiter must be at the start of the
///     message or follow a non-letter/digit, and must be followed by a non-whitespace character. A
///     closing delimiter must follow a non-whitespace character and be at the end of the message or
///     be followed by a non-letter/digit. Unmatched or overlapping delimiters are rendered literally.
/// </remarks>
public static class ChatFormatting
{
    private const char BoldDelimiter = '+';
    private const char ItalicDelimiter = '|';

    public static FormattedChatText Parse(string input)
    {
        if (string.IsNullOrEmpty(input))
            return FormattedChatText.FromPlain(input ?? string.Empty);

        var length = input.Length;
        var delimiters = new bool[length];
        var delimiterStyles = new ChatFormatStyle[length];

        // Mark delimiter characters, respecting backslash escapes.
        for (var i = 0; i < length; i++)
        {
            var c = input[i];
            if (c == '\\')
            {
                if (i + 1 < length && (input[i + 1] == '\\' || input[i + 1] == BoldDelimiter || input[i + 1] == ItalicDelimiter))
                    i++;
                continue;
            }

            if (c == BoldDelimiter)
            {
                delimiters[i] = true;
                delimiterStyles[i] = ChatFormatStyle.Bold;
            }
            else if (c == ItalicDelimiter)
            {
                delimiters[i] = true;
                delimiterStyles[i] = ChatFormatStyle.Italic;
            }
        }

        // Match properly nested delimiter pairs. Unmatched openings stay literal.
        var openStack = new List<int>();
        var matchedOpen = new bool[length];
        var matchedClose = new bool[length];

        for (var i = 0; i < length; i++)
        {
            if (!delimiters[i])
                continue;

            var style = delimiterStyles[i];
            var canOpen = CanOpen(input, i);
            var canClose = CanClose(input, i);

            if (canClose
                && openStack.Count > 0
                && delimiterStyles[openStack[^1]] == style
                && i > openStack[^1] + 1)
            {
                var open = openStack[^1];
                openStack.RemoveAt(openStack.Count - 1);
                matchedOpen[open] = true;
                matchedClose[i] = true;
            }
            else if (canOpen)
            {
                openStack.Add(i);
            }
        }

        var runs = new List<ChatFormatRun>();
        var currentText = new StringBuilder();
        var styles = new List<ChatFormatStyle>();
        var currentStyle = ChatFormatStyle.None;

        void Flush()
        {
            if (currentText.Length == 0)
                return;

            var text = currentText.ToString();
            if (runs.Count > 0 && runs[^1].Style == currentStyle)
                runs[^1] = new ChatFormatRun(runs[^1].Text + text, currentStyle);
            else
                runs.Add(new ChatFormatRun(text, currentStyle));

            currentText.Clear();
        }

        for (var i = 0; i < length; i++)
        {
            if (delimiters[i] && matchedOpen[i])
            {
                Flush();
                styles.Add(delimiterStyles[i]);
                currentStyle = CombineStyles(styles);
                continue;
            }

            if (delimiters[i] && matchedClose[i])
            {
                Flush();
                styles.RemoveAt(styles.Count - 1);
                currentStyle = CombineStyles(styles);
                continue;
            }

            if (input[i] == '\\'
                && i + 1 < length
                && (input[i + 1] == '\\' || input[i + 1] == BoldDelimiter || input[i + 1] == ItalicDelimiter))
            {
                currentText.Append(input[i + 1]);
                i++;
                continue;
            }

            currentText.Append(input[i]);
        }

        Flush();
        return new FormattedChatText(runs);
    }

    public static string Render(IReadOnlyList<ChatFormatRun> runs)
    {
        var markup = new StringBuilder();
        foreach (var run in runs)
        {
            if (run.Text.Length == 0)
                continue;

            var bold = (run.Style & ChatFormatStyle.Bold) != 0;
            var italic = (run.Style & ChatFormatStyle.Italic) != 0;

            if (bold)
                markup.Append("[bold]");
            if (italic)
                markup.Append("[italic]");

            markup.Append(FormattedMessage.EscapeText(run.Text));

            if (italic)
                markup.Append("[/italic]");
            if (bold)
                markup.Append("[/bold]");
        }

        return markup.ToString();
    }

    public static string ToPlainText(IReadOnlyList<ChatFormatRun> runs)
    {
        var plain = new StringBuilder();
        foreach (var run in runs)
            plain.Append(run.Text);

        return plain.ToString();
    }

    /// <summary>
    ///     Capitalizes the first visible character, skipping leading formatting delimiters and escapes.
    /// </summary>
    public static string CapitalizeFirstVisible(string input)
    {
        if (string.IsNullOrEmpty(input))
            return input;

        var index = 0;
        while (index < input.Length
               && (input[index] == BoldDelimiter
                   || input[index] == ItalicDelimiter
                   || input[index] == '\\'))
        {
            index++;
        }

        if (index >= input.Length)
            return input;

        var chars = input.ToCharArray();
        chars[index] = char.ToUpper(chars[index]);
        return new string(chars);
    }

    /// <summary>
    ///     Adds a period when the last visible character is a letter, skipping trailing formatting
    ///     delimiters and escapes. The period is appended after the marker so it is not swallowed by
    ///     the formatting span.
    /// </summary>
    public static string EnsurePeriod(string input)
    {
        if (string.IsNullOrEmpty(input))
            return input;

        var index = input.Length - 1;
        while (index >= 0
               && (input[index] == BoldDelimiter
                   || input[index] == ItalicDelimiter
                   || input[index] == '\\'))
        {
            index--;
        }

        if (index >= 0 && char.IsLetter(input[index]))
            return input + ".";

        return input;
    }

    private static ChatFormatStyle CombineStyles(List<ChatFormatStyle> styles)
    {
        var result = ChatFormatStyle.None;
        foreach (var style in styles)
            result |= style;

        return result;
    }

    private static bool CanOpen(string input, int index)
    {
        if (index + 1 >= input.Length || char.IsWhiteSpace(input[index + 1]))
            return false;

        return index == 0 || !char.IsLetterOrDigit(input[index - 1]);
    }

    private static bool CanClose(string input, int index)
    {
        if (index == 0 || char.IsWhiteSpace(input[index - 1]))
            return false;

        return index + 1 >= input.Length || !char.IsLetterOrDigit(input[index + 1]);
    }
}
