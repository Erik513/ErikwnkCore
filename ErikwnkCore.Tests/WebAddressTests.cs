namespace ErikwnkCore.Tests;

public class WebAddressTests
{
    [Theory]
    [InlineData("example.com", "https://example.com/")]
    [InlineData("  example.com/page?x=1  ", "https://example.com/page?x=1")]
    [InlineData("http://example.com/a", "http://example.com/a")]
    [InlineData("HTTPS://Example.com", "https://example.com/")]
    [InlineData("www.example.co.uk/path", "https://www.example.co.uk/path")]
    [InlineData("localhost:8080/app", "https://localhost:8080/app")]
    [InlineData("192.168.0.1", "https://192.168.0.1/")]
    [InlineData("example.com:8443/x", "https://example.com:8443/x")]
    public void AnAddress_IsCompleted(string typed, string expected)
    {
        Assert.True(WebAddress.TryNormalize(typed, out string address));
        Assert.Equal(expected, address);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    [InlineData("two words.com")]
    [InlineData("exa\u0001mple.com")]
    [InlineData("C:\\Users\\me\\file.txt")]
    [InlineData("\\\\server\\share")]
    [InlineData("nodot")]
    [InlineData("example.")]
    [InlineData("a.b")]
    [InlineData("ftp://example.com")]
    [InlineData("javascript:alert(1)")]
    [InlineData("mailto:me@example.com")]
    [InlineData("https://")]
    public void WhatIsNoAddress_IsRefused(string? typed)
    {
        Assert.False(WebAddress.TryNormalize(typed, out string address));
        Assert.Equal("", address);
    }

    [Theory]
    [InlineData("john@example.com")]
    [InlineData("user:secret@example.com")]
    public void SomethingWithAnAtSignAndNoScheme_IsNoWebAddress(string typed)
    {
        Assert.False(WebAddress.TryNormalize(typed, out _));
    }

    [Fact]
    public void AMailAddressThatStartsWithADigit_StaysAMailAddress()
    {
        Assert.True(WebAddress.TryNormalize("mailto:1a@example.com", out string mail, "http", "https", "mailto"));
        Assert.Equal("mailto:1a@example.com", mail);
        Assert.False(WebAddress.TryNormalize("mailto:1a@example.com", out _));
    }

    [Fact]
    public void OtherSchemes_AreTakenOnlyWhenAllowed()
    {
        Assert.True(WebAddress.TryNormalize("ftp://example.com/f", out string ftp, "http", "https", "ftp"));
        Assert.Equal("ftp://example.com/f", ftp);
        Assert.True(WebAddress.TryNormalize("mailto:me@example.com", out string mail, "mailto"));
        Assert.Equal("mailto:me@example.com", mail);
        Assert.False(WebAddress.TryNormalize("mailto:nobody", out _, "mailto"));
        Assert.True(WebAddress.TryNormalize("file:///C:/docs/a.txt", out _, "file"));
    }
}
