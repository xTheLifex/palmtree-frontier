using Content.Shared.Chat;
using NUnit.Framework;
using Robust.Shared.Utility;

namespace Content.Tests.Shared.Chat;

[Parallelizable]
[TestFixture]
[TestOf(typeof(ChatFormatting))]
public sealed class ChatFormattingTest
{
    [TestCase("hello", "hello", "hello")]
    [TestCase("+bold+", "bold", "[bold]bold[/bold]")]
    [TestCase("|italic|", "italic", "[italic]italic[/italic]")]
    [TestCase("Hello +bold+ world", "Hello bold world", "Hello [bold]bold[/bold] world")]
    [TestCase("(+bold+)", "(bold)", "([bold]bold[/bold])")]
    [TestCase("1+2+3", "1+2+3", "1+2+3")]
    [TestCase("C++", "C++", "C++")]
    [TestCase("A | B | C", "A | B | C", "A | B | C")]
    [TestCase("A |italic| B", "A italic B", "A [italic]italic[/italic] B")]
    [TestCase("foo+bar+baz", "foo+bar+baz", "foo+bar+baz")]
    [TestCase("+ bold +", "+ bold +", "+ bold +")]
    [TestCase("++", "++", "++")]
    [TestCase("\\+literal\\+", "+literal+", "+literal+")]
    [TestCase("\\|literal\\|", "|literal|", "|literal|")]
    [TestCase("\\\\", "\\", "\\\\")]
    [TestCase("+bold and |italic|+", "bold and italic", "[bold]bold and [/bold][bold][italic]italic[/italic][/bold]")]
    [TestCase("|a +b+ c|", "a b c", "[italic]a [/italic][bold][italic]b[/italic][/bold][italic] c[/italic]")]
    [TestCase("+a +b+ c+", "a b c", "[bold]a b c[/bold]")]
    [TestCase("|a |b| c|", "a b c", "[italic]a b c[/italic]")]
    [TestCase("[bold]hi[/bold]", "[bold]hi[/bold]", "\\[bold]hi\\[/bold]")]
    [TestCase("+open", "+open", "+open")]
    [TestCase("|open", "|open", "|open")]
    [TestCase("++a++", "a", "[bold]a[/bold]")]
    [TestCase("++a+", "+a", "+[bold]a[/bold]")]
    [TestCase("+a |b+ c|", "+a b+ c", "+a [italic]b+ c[/italic]")]
    [TestCase("", "", "")]
    public void ParseTest(string input, string expectedPlain, string expectedMarkup)
    {
        var parsed = ChatFormatting.Parse(input);

        Assert.Multiple(() =>
        {
            Assert.That(parsed.PlainText, Is.EqualTo(expectedPlain));
            Assert.That(parsed.Markup, Is.EqualTo(expectedMarkup));
        });
    }

    [TestCase("hello", "Hello")]
    [TestCase("+hello+", "+Hello+")]
    [TestCase("|hello|", "|Hello|")]
    [TestCase("+|hello|+", "+|Hello|+")]
    [TestCase("\\+hello", "\\+Hello")]
    [TestCase("123", "123")]
    [TestCase("+", "+")]
    [TestCase("", "")]
    public void CapitalizeFirstVisibleTest(string input, string expected)
    {
        Assert.That(ChatFormatting.CapitalizeFirstVisible(input), Is.EqualTo(expected));
    }

    [TestCase("hello", "hello.")]
    [TestCase("+hello+", "+hello+.")]
    [TestCase("|hello|", "|hello|.")]
    [TestCase("+hello+!", "+hello+!")]
    [TestCase("hello!", "hello!")]
    [TestCase("123", "123")]
    [TestCase("+123+", "+123+")]
    [TestCase("hello\\+", "hello\\+.")]
    [TestCase("", "")]
    public void EnsurePeriodTest(string input, string expected)
    {
        Assert.That(ChatFormatting.EnsurePeriod(input), Is.EqualTo(expected));
    }

    [Test]
    public void FromPlainEscapesMarkup()
    {
        var parsed = FormattedChatText.FromPlain("[bold]hi[/bold]");

        Assert.Multiple(() =>
        {
            Assert.That(parsed.PlainText, Is.EqualTo("[bold]hi[/bold]"));
            Assert.That(parsed.Markup, Is.EqualTo("\\[bold]hi\\[/bold]"));
            Assert.That(parsed.HasFormatting, Is.False);
        });
    }

    [Test]
    public void HasFormattingIsTrueForMatchedMarkers()
    {
        var parsed = ChatFormatting.Parse("+bold+");
        Assert.That(parsed.HasFormatting, Is.True);
    }

    [TestCase("+bold+")]
    [TestCase("|italic|")]
    [TestCase("+bold and |italic|+")]
    [TestCase("|a +b+ c|")]
    [TestCase("[bold]literal[/bold]")]
    public void MarkupIsValid(string input)
    {
        var parsed = ChatFormatting.Parse(input);
        Assert.DoesNotThrow(() => FormattedMessage.FromMarkupOrThrow(parsed.Markup));
    }
}
