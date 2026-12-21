using System.Globalization;
using System.Text.Encodings.Web;

namespace Unwalked.Api.Sharing;

/// <summary>
/// The public web page of a shared achievement, readable without the app.
/// </summary>
public static class SharePage
{
    public const string ContentType = "text/html; charset=utf-8";

    public const string DownloadUrl = "https://github.com/tuiiis/unwalked-android/releases/latest";

    private const string Style = """
        :root { --bg: #0b0f18; --panel: #141a26; --line: #2a3446; --fg: #e3e9f2; --muted: #a9b4c6; --accent: #8ec5ff; --on-accent: #0b1a2c; }
        * { box-sizing: border-box; }
        body { margin: 0; min-height: 100vh; display: flex; justify-content: center; color: var(--fg); font-family: "Nunito", ui-rounded, "SF Pro Rounded", system-ui, sans-serif;
          background: radial-gradient(60rem 36rem at 50% -12rem, rgba(142, 197, 255, 0.22), transparent 70%), radial-gradient(40rem 30rem at 110% 110%, rgba(31, 58, 92, 0.6), transparent 70%), var(--bg); }
        main { width: 100%; max-width: 440px; padding: 28px 20px 40px; display: flex; flex-direction: column; gap: 24px; animation: rise 0.5s ease-out both; }
        header { display: flex; align-items: center; gap: 10px; font-weight: 800; font-size: 1.1rem; letter-spacing: 0.01em; }
        .logo { width: 36px; height: 36px; border-radius: 50%; display: grid; place-items: center; background: var(--panel); border: 1px solid var(--line); }
        .logo svg { width: 20px; height: 20px; fill: var(--accent); }
        .picture { border-radius: 28px; overflow: hidden; border: 1px solid var(--line); box-shadow: 0 24px 60px rgba(0, 0, 0, 0.55), 0 0 0 6px rgba(142, 197, 255, 0.05); }
        .picture img { display: block; width: 100%; height: auto; }
        h1 { margin: 0; font-size: 1.6rem; line-height: 1.25; font-weight: 800; }
        .date { margin: 6px 0 0; color: var(--muted); }
        .invite { padding: 24px; border-radius: 24px; background: var(--panel); border: 1px solid var(--line); text-align: center; }
        .invite p { margin: 0 0 18px; font-size: 1.05rem; line-height: 1.45; }
        .download { display: flex; align-items: center; justify-content: center; gap: 10px; padding: 16px 24px; border-radius: 999px; background: linear-gradient(90deg, #8ec5ff, #e6f2ff); color: var(--on-accent); font-weight: 800; font-size: 1.05rem; text-decoration: none; transition: transform 0.15s ease, box-shadow 0.15s ease; }
        .download:hover { transform: translateY(-1px); box-shadow: 0 10px 30px rgba(142, 197, 255, 0.3); }
        .download svg { width: 20px; height: 20px; fill: currentColor; }
        .note { margin: 12px 0 0 !important; font-size: 0.85rem !important; color: var(--muted); }
        @keyframes rise { from { opacity: 0; transform: translateY(12px); } to { opacity: 1; transform: none; } }
        @media (prefers-reduced-motion: reduce) { main { animation: none; } .download { transition: none; } }
        """;

    private const string Logo = """<span class="logo"><svg viewBox="0 0 24 24" aria-hidden="true"><path d="M13.5,5.5c1.1,0 2,-0.9 2,-2s-0.9,-2 -2,-2 -2,0.9 -2,2 0.9,2 2,2zM9.8,8.9L7,23h2.1l1.8,-8 2.1,2v6h2v-7.5l-2.1,-2 0.6,-3C14.8,12 16.8,13 19,13v-2c-1.9,0 -3.5,-1 -4.3,-2.4l-1,-1.6c-0.4,-0.6 -1,-1 -1.7,-1 -0.3,0 -0.5,0.1 -0.8,0.1L6,8.3V13h2V9.6l1.8,-0.7"/></svg></span>""";

    private const string Invite = $$"""
        <section class="invite">
        <p>Unwalked shows where you have not walked yet.</p>
        <a class="download" href="{{DownloadUrl}}"><svg viewBox="0 0 24 24" aria-hidden="true"><path d="M11 4h2v9.2l3.6-3.6 1.4 1.4-6 6-6-6 1.4-1.4 3.6 3.6zM5 18h14v2H5z"/></svg>Download the app</a>
        <p class="note">For Android 8.0 or later</p>
        </section>
        """;

    /// <summary>
    /// Renders the page for a share with link previews for messengers.
    /// </summary>
    public static string Render(string achievementName, DateOnly achievedOn, string pageUrl, string imageUrl)
    {
        var name = HtmlEncoder.Default.Encode(achievementName);
        var date = HtmlEncoder.Default.Encode(achievedOn.ToString("d MMMM yyyy", CultureInfo.InvariantCulture));
        var page = HtmlEncoder.Default.Encode(pageUrl);
        var image = HtmlEncoder.Default.Encode(imageUrl);
        return Layout($"{name} · Unwalked", $$"""
            <meta property="og:type" content="website">
            <meta property="og:site_name" content="Unwalked">
            <meta property="og:title" content="{{name}}">
            <meta property="og:description" content="Shared from Unwalked on {{date}}">
            <meta property="og:url" content="{{page}}">
            <meta property="og:image" content="{{image}}">
            <meta name="twitter:card" content="summary_large_image">
            """, $$"""
            <div class="picture"><img src="{{image}}" alt="{{name}}" width="1080" height="1350"></div>
            <div>
            <h1>{{name}}</h1>
            <p class="date">Shared from Unwalked on {{date}}</p>
            </div>
            """);
    }

    /// <summary>
    /// Renders the page shown when a share does not exist or was removed.
    /// </summary>
    public static string RenderMissing() => Layout("Unwalked", string.Empty, """
        <div>
        <h1>This achievement is no longer shared.</h1>
        <p class="date">The person who shared it has removed it.</p>
        </div>
        """);

    private static string Layout(string title, string meta, string content) => $$"""
        <!DOCTYPE html>
        <html lang="en">
        <head>
        <meta charset="utf-8">
        <meta name="viewport" content="width=device-width, initial-scale=1">
        <meta name="robots" content="noindex">
        <meta name="theme-color" content="#0b0f18">
        <title>{{title}}</title>
        {{meta}}
        <style>
        {{Style}}
        </style>
        </head>
        <body>
        <main>
        <header>{{Logo}}Unwalked</header>
        {{content}}
        {{Invite}}
        </main>
        </body>
        </html>
        """;
}
