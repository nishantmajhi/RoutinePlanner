using Microsoft.AspNetCore.Http;

namespace RoutinePlanner.Web.Services;

/// <summary>
/// Which requests search engines are asked to leave out of their indexes.
///
/// The home page is the only public page. Everything else either edits the teacher list or shows
/// a routine, which names teachers alongside their working hours, and none of it has
/// authentication. The pages carry a robots meta tag as well, but the JSON endpoints cannot, and
/// the header covers both. wwwroot/robots.txt disallows the same paths.
///
/// Matching is by whole path segment, so "/add" covers "/add/style.css" but not "/addTeacher",
/// which is listed separately.
/// </summary>
public static class RobotsPolicy
{
    public const string HeaderName = "X-Robots-Tag";
    public const string HeaderValue = "noindex, nofollow";

    private static readonly PathString[] PrivatePrefixes =
    {
        "/addTeacher",
        "/editTeachers",
        "/preferences",
        "/routine",
        "/add",
        "/edit",
        "/teachers",
        "/teacher",
        "/courses",
        "/generate",
    };

    public static bool IsPrivate(PathString path) =>
        PrivatePrefixes.Any(prefix => path.StartsWithSegments(prefix, StringComparison.OrdinalIgnoreCase));
}
