using Microsoft.AspNetCore.Http;
using RoutinePlanner.Web.Services;
using Xunit;

namespace RoutinePlanner.Web.Tests;

/// <summary>The path matching behind the X-Robots-Tag header. WebPassTests checks what the app sends.</summary>
public class RobotsPolicyTests
{
    [Theory]
    [InlineData("/addTeacher")]
    [InlineData("/editTeachers")]
    [InlineData("/preferences")]
    [InlineData("/preferences/")]
    [InlineData("/preferences/script.js")]
    [InlineData("/routine")]
    [InlineData("/routine/42")]
    [InlineData("/add/")]
    [InlineData("/add/index.html")]
    [InlineData("/edit/")]
    [InlineData("/teachers")]
    [InlineData("/teacher/get/7")]
    [InlineData("/teacher/remove/7")]
    [InlineData("/courses")]
    [InlineData("/generate")]
    [InlineData("/ROUTINE/1")]
    public void PrivatePaths_AreMatched(string path) => Assert.True(RobotsPolicy.IsPrivate(new PathString(path)));

    [Theory]
    [InlineData("/")]
    [InlineData("/index.html")]
    [InlineData("/style.css")]
    [InlineData("/favicon.ico")]
    [InlineData("/robots.txt")]
    // Whole segments only: a prefix of a word is not a match.
    [InlineData("/additional")]
    [InlineData("/editor")]
    [InlineData("/routines")]
    [InlineData("/teacherslounge")]
    public void PublicPaths_AreNotMatched(string path) => Assert.False(RobotsPolicy.IsPrivate(new PathString(path)));
}
