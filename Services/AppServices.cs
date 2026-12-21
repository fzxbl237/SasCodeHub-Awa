using SasCodeHub.Data;

namespace SasCodeHub.Services;

/// <summary>Holds the repository service shared by every page.</summary>
public static class AppServices
{
    private static readonly Lazy<IPostService> s_posts = new(() => new PostService(AppPaths.DataDirectory));

    public static IPostService Posts => s_posts.Value;
}
