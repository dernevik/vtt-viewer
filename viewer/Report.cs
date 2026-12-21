using System.Net;
using System.Text;
using System.Xml.Linq;

namespace Viewer;

static class Report
{
    static string Escape(string value) => WebUtility.HtmlEncode(value);

    public static string Render(Item root)
    {
        var counts = root.Walk().CountBy(i => i.Tag).ToDictionary();
        var html = new StringBuilder("""
            <html lang="en"><head><meta charset="utf-8"/>
            <meta http-equiv="Content-Security-Policy" content="default-src 'none'; style-src 'unsafe-inline'"/>
            <title>VTT structural review</title>
            <style>
            *{box-sizing:border-box}body{margin:0 auto;padding:2rem 4%;max-width:78rem;background:#f4f6fa;color:#192c42;font:16px/1.5 system-ui,sans-serif}
            header{background:#152c44;color:white;padding:1.6rem 2rem;border-radius:12px;margin-bottom:1.5rem}
            h1{font-size:1.65rem;margin:0 0 .6rem}header p{margin:.5rem 0;color:#d2dfeb}
            details{background:white;border-left:2px solid #c8d6e1;margin:.35rem 0;padding-left:1rem}
            summary{cursor:pointer;padding:.5rem;overflow-wrap:anywhere}summary:hover{background:#ecf5f7}
            summary::marker{color:#607b94}b{color:#126566;font-size:.88rem;margin-right:.65rem}
            [data-tag="tf"],[data-tag="tc"]{border-left:3px solid #188280;margin:.65rem 0}
            [data-tag="tf"]>summary,[data-tag="tc"]>summary{font-weight:650;background:#e6f3f2}
            .flag,.warn{font-size:.8rem;font-weight:650;padding:.15rem .45rem;border-radius:4px;margin-right:.6rem}
            .flag{background:#fbe2e2;color:#8f2334}.warn{background:#fff1d2;color:#81510c}
            pre{white-space:pre-wrap;overflow-wrap:anywhere;font-size:.85rem;padding:1rem;background:#eff3f7}
            .empty{color:#52657a;padding:.4rem}
            [data-status="Inactive"]{border-left-color:#ac4556}
            [data-status="Inherited"]>summary{color:#586674}
            [data-tag="if"],[data-tag="else"],[data-tag="elseif"],[data-tag="for"],[data-tag="foreach"],[data-tag="while"]{border-left-color:#775797}
            @media(max-width:700px){body{padding:1rem}details{padding-left:.4rem}}
            </style></head><body><header><h1>VTT structural review</h1>
            """);
        html.Append($"<strong>{counts.GetValueOrDefault("tf")} fixtures · {counts.GetValueOrDefault("tc")} test cases · ");
        html.Append($"{counts.GetValueOrDefault("tc_definition")} case definitions · {counts.GetValueOrDefault("function_definition")} function definitions</strong>");
        html.Append($"<p>{root.Walk().Count(i => i.Status == Status.Inactive)} explicitly inactive · {root.Walk().Count(i => i.Unsupported)} unsupported entries including unresolved calls</p>");
        html.Append("<p>Source order only. Conditions are not evaluated. Expand unsupported items to inspect their XML. Calls are not resolved.</p>");
        html.Append("<p>Titles and names label sections. Other metadata such as IDs, attributes, trace links and failure settings is omitted.</p></header>");
        Write(root, html);
        return html.Append("</body></html>").ToString();
    }

    static void Write(Item item, StringBuilder html)
    {
        bool section = Table.Sections.ContainsKey(item.Tag);
        html.Append($"\n<details data-tag=\"{Escape(item.Tag)}\" data-status=\"{item.Status}\"");
        if (section || item.Children.Count > 0) html.Append(" open=\"open\"");
        html.Append("><summary>");
        var flag = item.Status switch {
            Status.Inactive => "Inactive",
            Status.Inherited => "Inactive parent",
            Status.Unknown => "Unknown activation",
            _ => ""
        };
        if (flag.Length > 0) html.Append($"<span class=\"flag\">{flag}</span>");
        if (item.Unsupported) html.Append("<span class=\"warn\">Unsupported</span>");
        html.Append($"<b>{Escape(item.Label)}</b> {Escape(item.Title)}</summary>");
        if (!section)
            html.Append("<pre>").Append(Escape(item.Source.ToString())).Append("</pre>");
        else if (item.Children.Count == 0)
            html.Append("<div class=\"empty\">No reviewable entries in this section.</div>");
        foreach (var child in item.Children) Write(child, html);
        html.Append("</details>\n");
    }
}
