using System.Net;
using System.Reflection;
using System.Text.Json;
using Markdig;
using Markdig.Extensions.AutoIdentifiers;

namespace DevDock.Core.Docs;

/// <summary>
/// 內嵌在 exe 裡的說明文件（docs/user-guide.md、docs/item-types.md、CHANGELOG.md）與截圖，轉成 HTML 後用瀏覽器開啟。
/// </summary>
public static class HelpDocs
{
    public const string ItemTypes = "item-types";
    public const string UserGuide = "user-guide";
    public const string Changelog = "changelog";

    private const string ImageResourcePrefix = "DevDock.docs.images.";

    private static readonly Dictionary<string, string> Titles = new()
    {
        [ItemTypes] = "DevDock 項目類型說明",
        [UserGuide] = "DevDock 使用手冊",
        [Changelog] = "DevDock 更新紀錄",
    };

    // 文件之間的連結在 md 裡寫 .md（GitHub 與 zip 內可點），轉成 HTML 時改指向同資料夾的 .html。
    // 只處理這兩份內建文件，其他連結一律不動。
    private static readonly System.Text.RegularExpressions.Regex DocLink =
        new(@"\]\((item-types|user-guide)\.md(#[^)\s]*)?\)", System.Text.RegularExpressions.RegexOptions.Compiled);

    // 文件是自己寫的，仍關閉原始 HTML，避免日後內容被當成網頁程式執行
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UsePipeTables()
        .UseAutoIdentifiers(AutoIdentifierOptions.GitHub)
        .DisableHtml()
        .Build();

    public static string ReadMarkdown(string name)
    {
        if (!Titles.ContainsKey(name))
        {
            throw new ArgumentException($"沒有這份文件：{name}", nameof(name));
        }

        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream($"DevDock.docs.{name}.md")
            ?? throw new InvalidOperationException($"找不到內建文件 {name}。");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    /// <summary>
    /// 轉成完整的 HTML 頁面。scrollToType 為項目類型（例如 ssh）時，開啟後捲到該類型的段落。
    /// </summary>
    public static string RenderHtml(string markdown, string title, string? scrollToType = null)
    {
        var body = Markdown.ToHtml(DocLink.Replace(markdown, "]($1.html$2)"), Pipeline);

        var script = "";
        if (!string.IsNullOrWhiteSpace(scrollToType))
        {
            // 標題格式為「名稱（type）」；type 以 JSON 字串嵌入，不會跳出 script
            var marker = JsonSerializer.Serialize("（" + scrollToType + "）");
            script = $$"""
                <script>
                  const marker = {{marker}};
                  const target = [...document.querySelectorAll('h2')].find(h => h.textContent.includes(marker));
                  if (target) { target.scrollIntoView(); target.classList.add('focus'); }
                </script>
                """;
        }

        return $$"""
            <!DOCTYPE html>
            <html lang="zh-Hant-TW">
            <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <title>{{WebUtility.HtmlEncode(title)}}</title>
            <style>
              :root { color-scheme: light; }
              body { font-family: "Segoe UI", "Microsoft JhengHei UI", sans-serif; font-size: 15px; line-height: 1.7;
                     color: #1f2937; background: #f5f7fa; margin: 0; }
              main { max-width: 960px; margin: 0 auto; padding: 32px 40px 80px; background: #fff; min-height: 100vh; box-sizing: border-box; }
              h1 { font-size: 26px; border-bottom: 2px solid #3b82f6; padding-bottom: 8px; }
              h2 { font-size: 20px; margin-top: 40px; padding: 4px 10px; border-left: 4px solid #3b82f6; background: #f8fafc; scroll-margin-top: 16px; }
              h2.focus { background: #fef3c7; border-left-color: #f59e0b; }
              h3 { font-size: 16px; margin-top: 28px; }
              table { border-collapse: collapse; width: 100%; margin: 12px 0; font-size: 14px; }
              th, td { border: 1px solid #e5e7eb; padding: 6px 10px; text-align: left; vertical-align: top; }
              th { background: #f3f4f6; }
              code { font-family: "Cascadia Mono", Consolas, monospace; font-size: 13px; background: #f3f4f6; padding: 1px 5px; border-radius: 4px; }
              pre { background: #1f2a37; color: #e5e7eb; padding: 14px 16px; border-radius: 8px; overflow-x: auto; }
              pre code { background: none; color: inherit; padding: 0; }
              blockquote { margin: 12px 0; padding: 8px 14px; background: #eff6ff; border-left: 4px solid #93c5fd; color: #374151; }
              blockquote p { margin: 0; }
              a { color: #2563eb; }
              img { max-width: 100%; height: auto; border: 1px solid #e5e7eb; border-radius: 8px; margin: 8px 0; }
              hr { border: none; border-top: 1px solid #e5e7eb; margin: 32px 0; }
            </style>
            </head>
            <body>
            <main>
            {{body}}
            </main>
            {{script}}
            </body>
            </html>
            """;
    }

    /// <summary>
    /// 把內建文件與截圖寫到 directory，回傳 name 對應的 HTML 路徑。
    /// 一次寫出全部文件，文件之間的連結與圖片才找得到；scrollToType 只套用在 name 這一份。
    /// </summary>
    public static string WriteHtml(string directory, string name, string? scrollToType = null)
    {
        if (!Titles.ContainsKey(name))
        {
            throw new ArgumentException($"沒有這份文件：{name}", nameof(name));
        }

        Directory.CreateDirectory(directory);
        var utf8 = new System.Text.UTF8Encoding(false);

        foreach (var doc in Titles.Keys)
        {
            var scroll = doc == name ? scrollToType : null;
            File.WriteAllText(Path.Combine(directory, doc + ".html"), RenderHtml(ReadMarkdown(doc), Titles[doc], scroll), utf8);
        }

        WriteImages(Path.Combine(directory, "images"));
        return Path.Combine(directory, name + ".html");
    }

    private static void WriteImages(string directory)
    {
        var assembly = Assembly.GetExecutingAssembly();
        Directory.CreateDirectory(directory);

        foreach (var resource in assembly.GetManifestResourceNames().Where(n => n.StartsWith(ImageResourcePrefix, StringComparison.Ordinal)))
        {
            // 檔名來自內嵌資源（建置時固定），不接受外部輸入
            var fileName = resource[ImageResourcePrefix.Length..];
            using var source = assembly.GetManifestResourceStream(resource)!;
            using var target = File.Create(Path.Combine(directory, fileName));
            source.CopyTo(target);
        }
    }
}
