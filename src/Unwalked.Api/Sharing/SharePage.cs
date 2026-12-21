using System.Globalization;
using System.Text.Encodings.Web;

namespace Unwalked.Api.Sharing;

/// <summary>
/// The public web page of a shared achievement, readable without the app.
/// </summary>
public static class SharePage
{
    public const string ContentType = "text/html; charset=utf-8";

    /// <summary>
    /// Renders the page for a share with link previews for messengers.
    /// </summary>
    public static string Render(string achievementName, DateOnly achievedOn, string pageUrl, string imageUrl)
    {
        var name = HtmlEncoder.Default.Encode(achievementName);
        var date = HtmlEncoder.Default.Encode(achievedOn.ToString("d MMMM yyyy", CultureInfo.InvariantCulture));
        var page = HtmlEncoder.Default.Encode(pageUrl);
        var image = HtmlEncoder.Default.Encode(imageUrl);
        return $$"""
            <!DOCTYPE html>
            <html lang="en">
            <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <meta name="robots" content="noindex">
            <title>{{name}} · Unwalked</title>
            <meta property="og:type" content="website">
            <meta property="og:site_name" content="Unwalked">
            <meta property="og:title" content="{{name}}">
            <meta property="og:description" content="Shared from Unwalked on {{date}}">
            <meta property="og:url" content="{{page}}">
            <meta property="og:image" content="{{image}}">
            <meta name="twitter:card" content="summary_large_image">
            <style>
            body { margin: 0; min-height: 100vh; display: flex; align-items: center; justify-content: center; background: #0b1220; color: #e6edf7; font-family: system-ui, sans-serif; }
            main { max-width: 480px; padding: 24px; text-align: center; }
            img { width: 100%; border-radius: 16px; }
            h1 { font-size: 1.5rem; margin: 20px 0 4px; }
            p { color: #9aa8bd; margin: 4px 0; }
            </style>
            </head>
            <body>
            <main>
            <img src="{{image}}" alt="{{name}}">
            <h1>{{name}}</h1>
            <p>Shared from Unwalked on {{date}}</p>
            <p>Unwalked shows where you have not walked yet.</p>
            </main>
            </body>
            </html>
            """;
    }

    /// <summary>
    /// Renders the page shown when a share does not exist or was removed.
    /// </summary>
    public static string RenderMissing() => """
        <!DOCTYPE html>
        <html lang="en">
        <head>
        <meta charset="utf-8">
        <meta name="viewport" content="width=device-width, initial-scale=1">
        <meta name="robots" content="noindex">
        <title>Unwalked</title>
        </head>
        <body>
        <p>This achievement is no longer shared.</p>
        </body>
        </html>
        """;
}
