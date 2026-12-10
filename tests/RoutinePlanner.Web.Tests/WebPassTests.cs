using System.Net;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using RoutinePlanner.Web.Data;
using RoutinePlanner.Web.Models;
using RoutinePlanner.Web.Tests.TestHelpers;
using Xunit;

namespace RoutinePlanner.Web.Tests;

/// <summary>
/// What crawlers and link previews are told, asserted on the responses the running app sends rather
/// than on the files in wwwroot: the clean URLs (/addTeacher, /routine/{id}) are served by
/// controllers, and /routine/{id} is composed at request time, so a tag in a file on disk is not
/// proof that a client receives it.
///
/// The home page is the one public page. Every other page edits teachers or shows a routine with
/// teachers' names and working hours in it, so it is kept out of search indexes by a meta tag, by
/// the X-Robots-Tag header (which also covers the JSON endpoints, where a meta tag cannot go), and
/// by robots.txt. The app has no public address, so nothing here may carry one: no og:url, no
/// canonical link, no og:image (which must be absolute) and no sitemap.
/// </summary>
public class WebPassTests : IAsyncLifetime
{
    private const string NoIndex = "noindex, nofollow";

    private RoutinePlannerTestApp _app = null!;
    private HttpClient _client = null!;

    public ValueTask InitializeAsync()
    {
        _app = new RoutinePlannerTestApp();
        _client = _app.CreateClient();
        return ValueTask.CompletedTask;
    }

    public ValueTask DisposeAsync()
    {
        _client.Dispose();
        _app.Dispose();
        return ValueTask.CompletedTask;
    }

    private long SaveRoutine()
    {
        var routine = new FormattedRoutine
        {
            ["Monday"] = new List<FormattedSlot>
            {
                new()
                {
                    TimeSlot = new TimeSlot { Start = "08:00", End = "09:00" },
                    Classes = new Dictionary<string, SlotAssignment?>
                    {
                        ["1A"] = new SlotAssignment { Subject = "MTH101", Teacher = "Test Teacher" },
                    },
                },
            },
        };

        using var scope = _app.Services.CreateScope();
        return scope.ServiceProvider.GetRequiredService<RoutineRepository>().Save(routine);
    }

    private async Task<(HttpResponseMessage Response, string Body)> Get(string path)
    {
        var response = await _client.GetAsync(path);
        return (response, await response.Content.ReadAsStringAsync());
    }

    /// <summary>Every &lt;meta&gt; in the document as a dictionary of its attributes, in any order.</summary>
    private static List<Dictionary<string, string>> MetaTags(string html) =>
        Regex.Matches(html, @"<meta\b[^>]*>", RegexOptions.IgnoreCase)
            .Select(tag => Regex.Matches(tag.Value, @"([\w:-]+)\s*=\s*""([^""]*)""")
                .ToDictionary(a => a.Groups[1].Value.ToLowerInvariant(), a => a.Groups[2].Value))
            .ToList();

    /// <summary>The content of the meta tag whose name or property is <paramref name="key"/>, or null.</summary>
    private static string? Meta(string html, string key) =>
        MetaTags(html)
            .FirstOrDefault(m =>
                (m.TryGetValue("name", out var n) && n == key) ||
                (m.TryGetValue("property", out var p) && p == key))
            ?.GetValueOrDefault("content");

    private static string? RobotsHeader(HttpResponseMessage response) =>
        response.Headers.TryGetValues("X-Robots-Tag", out var values) ? string.Join(", ", values) : null;

    [Fact]
    public async Task HomePage_CarriesLanguageTitleDescriptionAndSocialTags_WithoutAnyAddress()
    {
        var (response, html) = await Get("/");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Matches(@"<html\s+lang=""en""", html);
        Assert.Contains("<title>Routine Planner</title>", html);

        var description = Meta(html, "description");
        Assert.NotNull(description);
        Assert.InRange(description!.Length, 70, 160);

        Assert.Equal("Routine Planner", Meta(html, "og:title"));
        Assert.Equal(description, Meta(html, "og:description"));
        Assert.Equal("website", Meta(html, "og:type"));
        Assert.Equal("summary", Meta(html, "twitter:card"));
        Assert.Equal("Routine Planner", Meta(html, "twitter:title"));
        Assert.Equal(description, Meta(html, "twitter:description"));

        // There is no public address, so nothing that has to be one.
        Assert.Null(Meta(html, "og:url"));
        Assert.Null(Meta(html, "og:image"));
        Assert.Null(Meta(html, "twitter:image"));
        Assert.DoesNotMatch(@"rel\s*=\s*""canonical""", html);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/index.html")]
    public async Task HomePage_IsLeftIndexable(string path)
    {
        var (response, html) = await Get(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Null(Meta(html, "robots"));
        Assert.Null(RobotsHeader(response));
    }

    [Theory]
    [InlineData("/style.css")]
    [InlineData("/favicon.ico")]
    [InlineData("/robots.txt")]
    public async Task HomePageAssets_AreNotMarkedNoIndex(string path)
    {
        var (response, _) = await Get(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Null(RobotsHeader(response));
    }

    [Theory]
    [InlineData("/addTeacher", "Add Teacher")]
    [InlineData("/editTeachers", "Edit Teachers")]
    [InlineData("/preferences", "Generate Routine")]
    // The same three pages are also reachable straight from wwwroot by their folders.
    [InlineData("/add/", "Add Teacher")]
    [InlineData("/edit/", "Edit Teachers")]
    [InlineData("/preferences/", "Generate Routine")]
    public async Task EditingPages_AreServedNoIndex_InTheMarkupAndTheHeader(string path, string title)
    {
        var (response, html) = await Get(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains($"<title>{title}</title>", html);
        Assert.Matches(@"<html\s+lang=""en""", html);
        Assert.Equal(NoIndex, Meta(html, "robots"));
        Assert.Equal(NoIndex, RobotsHeader(response));
    }

    [Fact]
    public async Task RoutinePageById_IsServedNoIndex_InTheMarkupAndTheHeader()
    {
        var id = SaveRoutine();

        var (response, html) = await Get($"/routine/{id}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains($"<title>Routine - No. {id}</title>", html);
        Assert.Contains("Test Teacher", html);
        Assert.Equal(NoIndex, Meta(html, "robots"));
        Assert.Equal(NoIndex, RobotsHeader(response));
    }

    [Fact]
    public async Task LatestRoutinePage_IsServedNoIndex_InTheMarkupAndTheHeader()
    {
        SaveRoutine();

        var (response, html) = await Get("/routine");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(NoIndex, Meta(html, "robots"));
        Assert.Equal(NoIndex, RobotsHeader(response));
    }

    [Theory]
    [InlineData("/teachers")]
    [InlineData("/teacher/get/1")]
    [InlineData("/courses")]
    [InlineData("/routine/999999")]
    public async Task DataEndpoints_CarryTheNoIndexHeader(string path)
    {
        var (response, _) = await Get(path);

        Assert.Equal(NoIndex, RobotsHeader(response));
    }

    [Fact]
    public async Task GenerateEndpoint_CarriesTheNoIndexHeader_EvenWhenItRefusesTheRequest()
    {
        using var response = await _client.PostAsync("/generate",
            new StringContent("{}", System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(NoIndex, RobotsHeader(response));
    }

    [Fact]
    public async Task RobotsTxt_IsServedAsPlainText_AndDisallowsEveryPrivatePath()
    {
        var (response, body) = await Get("/robots.txt");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/plain", response.Content.Headers.ContentType?.MediaType);

        var lines = body.Split('\n').Select(l => l.Trim()).ToList();
        Assert.Contains("User-agent: *", lines);

        foreach (var path in new[]
                 {
                     "/addTeacher", "/editTeachers", "/preferences", "/routine",
                     "/add/", "/edit/",
                     "/teachers", "/teacher/", "/courses", "/generate",
                 })
        {
            Assert.Contains($"Disallow: {path}", lines);
        }

        // The home page stays crawlable, and there is no address to point a sitemap at.
        Assert.DoesNotContain("Disallow: /", lines);
        Assert.DoesNotContain(lines, l => l.StartsWith("Sitemap:", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ThereIsNoSitemap()
    {
        var (response, _) = await Get("/sitemap.xml");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("/style.css")]
    [InlineData("/add/style.css")]
    [InlineData("/edit/style.css")]
    [InlineData("/preferences/style.css")]
    [InlineData("/routine/style.css")]
    public async Task EveryStylesheet_TurnsOffOverscrollOnTheDocument(string path)
    {
        var (response, css) = await Get(path);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Matches(@"html\s*,\s*body\s*\{[^}]*overscroll-behavior\s*:\s*none\s*;", css);
    }
}
