using System.Net;
using System.Text;
using System.Xml.Linq;

namespace Viewer;

static class Report
{
    const int LargeReportEntries = 1000;
    static string Escape(string value) => WebUtility.HtmlEncode(value);

    static bool HasWarning(Item item) => item.Unsupported || item.Status == Status.Unknown ||
        item.Values?.Review != null || item.BreakOnFail == "unknown";

    public static string Render(Item root, Selection? selection = null)
    {
        var items = root.Walk().Where(i => selection == null || selection.Included.Contains(i.Source)).ToList();
        var counts = items.CountBy(i => i.Tag).ToDictionary();
        var ids = items.Select((item, index) => (item.Source, Id: $"entry-{index+1}"))
            .ToDictionary(pair => pair.Source, pair => pair.Id);
        var warnings = items.Where(HasWarning).ToList();
        var warningPath = warnings.SelectMany(i => i.Source.AncestorsAndSelf()).ToHashSet();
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
            .flag,.warn,.external,.setting{font-size:.8rem;font-weight:650;padding:.15rem .45rem;border-radius:4px;margin-right:.6rem}
            .external,.setting{background:#e5effc;color:#224e84}
            .flag{background:#fbe2e2;color:#8f2334}.warn{background:#fff1d2;color:#81510c}
            pre{white-space:pre-wrap;overflow-wrap:anywhere;font-size:.85rem;padding:1rem;background:#eff3f7}
            .empty{color:#52657a;padding:.4rem}
            .value{display:block;margin:.25rem 0 0 1.2rem;font: .92rem/1.6 Consolas,monospace;white-space:pre-wrap}
            .value small{font: .8rem system-ui;color:#52657a}
            .value .issue{color:#9a370a}
            [data-kind="Code"]{padding:.75rem;background:#182f42;color:#edf6ff;border-radius:4px;tab-size:4}
            [data-kind="Code"] .issue{color:#ffd4a6}
            [data-tag="comment"]>summary,[data-kind="Message"]{white-space:pre-wrap;color:#405870}
            [data-status="Inactive"]{border-left-color:#ac4556}
            [data-status="Inherited"]>summary{color:#586674}
            [data-tag="if"],[data-tag="else"],[data-tag="elseif"],[data-tag="for"],[data-tag="foreach"],[data-tag="while"]{border-left-color:#775797}
            @media(max-width:700px){body{padding:1rem}details{padding-left:.4rem}}
            nav{background:white;border:1px solid #d5dee9;border-radius:10px;padding:.9rem 1rem;margin-bottom:1rem}
            a{color:#145987;text-underline-offset:.2em;overflow-wrap:anywhere}
            nav label,label[for="warnings"]{cursor:pointer;font-weight:650}
            nav ol{max-height:35vh;overflow:auto;margin:.75rem 0 0;padding-left:2.4rem}
            nav li{padding:.2rem .4rem}nav li:nth-child(odd){background:#f4f6fa}
            nav p{display:flex;flex-wrap:wrap;gap:.45rem;margin:0 0 .85rem}
            nav p a{font-size:.88rem;background:#fff2d6;color:#754504;padding:.2rem .5rem;border-radius:.3rem}
            #index:not(:checked)~ol,#warnings:checked~main details:not(.warning-path),
            #warnings:checked~nav li:not(.warning-path){display:none}
            #warnings:checked+label{background:#ffedc5;padding:.2rem .4rem}
            details:target>summary{outline:2px solid #18788a;outline-offset:-2px}
            .top{position:fixed;bottom:1rem;right:1rem;background:#fff;padding:.35rem .7rem;border:1px solid #c8d6e1;border-radius:1rem}
            header{overflow-wrap:anywhere}
            nav:empty{display:none}
            </style></head><body id="top"><header><h1>VTT structural review</h1>
            """);
        if (selection != null)
            html.Append($"<p>{Escape(selection.Description)}. Counts cover matching subtrees and parent headings. Other steps, including parent setup, may be omitted.</p>");
        if (items.Count >= LargeReportEntries)
            html.Append("<p>Large report. Expand a case or definition to review its steps. Headings with warnings inside are marked.</p>");
        html.Append($"<strong>{counts.GetValueOrDefault("tf")} fixtures · {counts.GetValueOrDefault("tc")} inline cases · ");
        html.Append($"{items.Count(i => Table.IsCase(i.Tag) && i.Tag != "tc")} case calls or lists · ");
        html.Append($"{counts.GetValueOrDefault("tc_definition")} case definitions · {counts.GetValueOrDefault("function_definition")} function definitions</strong>");
        html.Append($"<p>{items.Count(i => i.Status == Status.Inactive)} explicitly inactive · {warnings.Count} entries with warnings</p>");
        var external = items.Count(i => i.Values?.External == true);
        if (external > 0) html.Append($"<p>{external} external calls · CAPL and .NET targets are unverified. No external code is loaded.</p>");
        html.Append("<p>Source order only. Defaults and review notes follow vTESTstudio 11. Declarations show initial values. Calls and conditions are not evaluated. Expand an operation to inspect its XML.</p>");
        html.Append("<p>Explicit Break on Fail settings are shown. Other metadata such as attributes and trace links is omitted.</p>");
        if (items.Any(i => i.Values?.Review != null))
            html.Append("<p>Review flags highlight command settings to check against vTESTstudio 11.</p>");
        html.Append("</header>");
        if (warnings.Count > 0)
            html.Append("<input type=\"checkbox\" id=\"warnings\"/> <label for=\"warnings\">Show only warnings and their parents</label>");
        html.Append("<nav aria-label=\"Report navigation\">");
        if (warnings.Count > 0)
        {
            html.Append("<strong>Warnings by element</strong> · jump to first occurrence<p>");
            foreach (var group in warnings.GroupBy(i => i.Tag).OrderByDescending(g => g.Count()))
                html.Append($"<a href=\"#{ids[group.First().Source]}\">{Escape(group.Key)} ({group.Count()})</a>");
            html.Append("</p>");
        }
        var index = items.Where(i => Table.IsCase(i.Tag) || i.Tag is "tf" or "ts" or "tc_definition" or "function_definition" or "ts_definition").ToList();
        if (index.Count > 0)
        {
            html.Append($"<input type=\"checkbox\" id=\"index\"/> <label for=\"index\">Browse fixtures, cases, sequences and definitions ({index.Count})</label><ol>");
            foreach (var i in index)
            {
                var depth = i.Source.Ancestors(Table.Ns+"tf").Count();
                var context = warningPath.Contains(i.Source) ? "warning-path" : "";
                var heading = Table.IsCase(i.Tag) && i.Tag != "tc" ? "Case call" : i.Label;
                html.Append($"<li class=\"{context}\" style=\"padding-left:{depth}rem\"><a href=\"#{ids[i.Source]}\">{Escape(heading)} · {Escape(i.Title)}</a></li>");
            }
            html.Append("</ol>");
        }
        html.Append("</nav><a class=\"top\" href=\"#top\">Back to top</a><main>");
        Write(root, html, ids, warningPath);
        return html.Append("</main></body></html>").ToString();
    }

    static void Write(Item item, StringBuilder html, Dictionary<XElement,string> ids, HashSet<XElement> warningPath)
    {
        if (!ids.TryGetValue(item.Source, out var id)) return;
        bool section = Table.Sections.ContainsKey(item.Tag);
        html.Append($"\n<details id=\"{id}\" data-tag=\"{Escape(item.Tag)}\" data-status=\"{item.Status}\"");
        if (warningPath.Contains(item.Source)) html.Append(" class=\"warning-path\"");
        bool folded = ids.Count >= LargeReportEntries &&
            item.Tag is "tc" or "tc_definition" or "function_definition" or "ts_definition";
        if (!folded && (section || item.Children.Count > 0)) html.Append(" open=\"open\"");
        html.Append("><summary>");
        if (folded && warningPath.Contains(item.Source) && !HasWarning(item))
            html.Append("<span class=\"warn\">Warnings inside</span>");
        var flag = item.Status switch {
            Status.Inactive => "Inactive",
            Status.Inherited => "Inactive parent",
            Status.Unknown => "Unknown activation",
            _ => ""
        };
        if (flag.Length > 0) html.Append($"<span class=\"flag\">{flag}</span>");
        if (item.BreakOnFail is string setting)
        {
            var style = setting == "unknown" ? "warn" : "setting";
            html.Append($"<span class=\"{style}\">Break on Fail {setting}</span>");
        }
        if (item.Values?.External == true) html.Append("<span class=\"external\">External</span>");
        if (item.Unsupported) html.Append(item.Values == null ? "<span class=\"warn\">Unsupported</span>" :
            "<span class=\"warn\">Incomplete</span>");
        var repeatName = (Table.IsCase(item.Tag) && item.Tag != "tc" || item.Tag == "tttestsequence")
            && item.Title == item.Source.Element(Table.Ns+"name")?.Value.Trim();
        html.Append($"<b>{Escape(item.Label)}</b> {Escape(repeatName ? "" : item.Title)}");
        if (item.Values?.Review is string reason)
            html.Append($" <span class=\"warn\">Review · {Escape(reason)}</span>");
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
        if (item.Values?.Definition is XElement candidate && ids.TryGetValue(candidate, out var destination))
            html.Append($"<a href=\"#{destination}\">View matching local definition</a>");
        if (!section)
            html.Append("<pre>").Append(Escape(item.Source.ToString())).Append("</pre>");
        else if (item.Children.Count == 0)
            html.Append("<div class=\"empty\">No reviewable entries in this section.</div>");
        foreach (var child in item.Children) Write(child, html, ids, warningPath);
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
