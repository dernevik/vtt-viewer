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
            .flag,.warn,.external{font-size:.8rem;font-weight:650;padding:.15rem .45rem;border-radius:4px;margin-right:.6rem}
            .external{background:#e5effc;color:#224e84}
            .flag{background:#fbe2e2;color:#8f2334}.warn{background:#fff1d2;color:#81510c}
            pre{white-space:pre-wrap;overflow-wrap:anywhere;font-size:.85rem;padding:1rem;background:#eff3f7}
            .empty{color:#52657a;padding:.4rem}
            .value{display:block;margin:.25rem 0 0 1.2rem;font: .92rem/1.6 Consolas,monospace;white-space:pre-wrap}
            .value small{font: .8rem system-ui;color:#52657a}
            .value .issue{color:#9a370a}
            [data-status="Inactive"]{border-left-color:#ac4556}
            [data-status="Inherited"]>summary{color:#586674}
            [data-tag="if"],[data-tag="else"],[data-tag="elseif"],[data-tag="for"],[data-tag="foreach"],[data-tag="while"]{border-left-color:#775797}
            @media(max-width:700px){body{padding:1rem}details{padding-left:.4rem}}
            </style></head><body><header><h1>VTT structural review</h1>
            """);
        html.Append($"<strong>{counts.GetValueOrDefault("tf")} fixtures · {counts.GetValueOrDefault("tc")} test cases · ");
        html.Append($"{counts.GetValueOrDefault("tc_definition")} case definitions · {counts.GetValueOrDefault("function_definition")} function definitions</strong>");
        html.Append($"<p>{root.Walk().Count(i => i.Status == Status.Inactive)} explicitly inactive · {root.Walk().Count(i => i.Unsupported)} incomplete or unsupported entries</p>");
        var external = root.Walk().Count(i => i.Values?.External == true);
        if (external > 0) html.Append($"<p>{external} external calls · CAPL and .NET targets are unverified. No external code is loaded.</p>");
        html.Append("<p>Source order only. Declarations show initial values. Calls and conditions are not evaluated. Expand an operation to inspect its XML.</p>");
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
        if (item.Values?.External == true) html.Append("<span class=\"external\">External</span>");
        if (item.Unsupported) html.Append(item.Values == null ? "<span class=\"warn\">Unsupported</span>" :
            "<span class=\"warn\">Incomplete</span>");
        html.Append($"<b>{Escape(item.Label)}</b> {Escape(item.Title)}");
        if (item.Values != null)
            foreach (var line in item.Values.Lines)
            {
                html.Append($" <span class=\"value\" data-kind=\"{line.Kind}\">");
                if (line.Caption != null) html.Append($"<b>{Escape(line.Caption)} </b>");
                if (line.Target != null)
                {
                    WriteOperand(line.Target, html);
                    html.Append(' ').Append(Escape(line.Operator ?? (line.Kind == LineKind.Declaration ? "initially" : "←"))).Append(' ');
                }
                WriteOperand(line.Value, html, line.Unit);
                html.Append("</span>");
            }
        html.Append("</summary>");
        if (!section)
            html.Append("<pre>").Append(Escape(item.Source.ToString())).Append("</pre>");
        else if (item.Children.Count == 0)
            html.Append("<div class=\"empty\">No reviewable entries in this section.</div>");
        foreach (var child in item.Children) Write(child, html);
        html.Append("</details>\n");
    }

    static void WriteOperand(Operand operand, StringBuilder html, string? unit = null)
    {
        html.Append(operand.Unknown ? "<span class=\"issue\">" : "<span>");
        html.Append(Escape(operand.Text)).Append("</span>");
        if (unit != null) html.Append(' ').Append(Escape(unit));
        if (operand.Note != null) html.Append($"<small> ({Escape(operand.Note)})</small>");
    }
}
