using System.Net;
using Xunit;

namespace NPPE.IntegrationTests;

/// <summary>Regression tests for user-controlled values reflected into pages.</summary>
public class OutputEncodingSecurityTests : IClassFixture<NppeWebAppFactory>
{
    private readonly NppeWebAppFactory _factory;
    public OutputEncodingSecurityTests(NppeWebAppFactory factory) => _factory = factory;

    [Fact]
    public async Task Register_confirmation_html_encodes_the_email_query_value()
    {
        var client = WebTest.NewClient(_factory);
        var payload = "<img src=x onerror=alert(1)>@x.com";

        var res = await client.GetAsync("/Account/RegisterConfirmation?email=" + Uri.EscapeDataString(payload));
        var html = await res.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.DoesNotContain("<img src=x onerror", html);
        Assert.Contains("&lt;img src=x onerror=alert(1)&gt;", html);
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("https://evil.example/phish")]
    [InlineData("//evil.example")]
    public async Task Payment_success_page_drops_non_local_return_urls(string returnUrl)
    {
        var client = await WebTest.LoggedInAsync(_factory, WebTest.StudentEmail, WebTest.StudentPassword);

        var html = await client.GetStringAsync("/Payments/Success?ReturnUrl=" + Uri.EscapeDataString(returnUrl));

        // The unsafe value must never become a link target; the default CTA is shown instead.
        // (The language switcher echoes the current URL percent-encoded into /set-culture,
        // which only ever redirects locally, so search for href targets specifically.)
        Assert.DoesNotContain("href=\"" + returnUrl, html);
        Assert.DoesNotContain("href=\"javascript:", html);
        Assert.Contains("href=\"/Student/Exams\"", html);
    }

    [Fact]
    public async Task Payment_success_page_keeps_a_local_return_url()
    {
        var client = await WebTest.LoggedInAsync(_factory, WebTest.StudentEmail, WebTest.StudentPassword);

        var html = await client.GetStringAsync("/Payments/Success?ReturnUrl=" + Uri.EscapeDataString("/Student/Study/Section?n=2"));

        Assert.Contains("href=\"/Student/Study/Section?n=2\"", html);
    }
}
