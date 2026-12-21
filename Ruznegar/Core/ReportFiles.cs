using System.Net;
using System.Text;
using System.Globalization;

namespace Ruznegar;

public sealed partial class MonthReport
{
    string L(string fa, string en) => Iranian ? fa : en;
    string Totals => L("جمع کل", "Total");
    string Complete => L("انجام‌شده", "Completed");
    string Open => L("باقی‌مانده", "Open");
    string TaskName => L("عنوان کار", "Task");
    string GroupTitle => L("گروه کاری", "Task group");
    string Day => L("تاریخ", "Date");
    string Hour => L("ساعت", "Time");
    string Project => L("پروژه", "Project");
    string State => L("وضعیت", "Status");

    public string Csv(bool details)
    {
        static string Cell(string field)
        {
            // Keep user text as text when opening CSV files in a spreadsheet.
            var value = field.TrimStart();
            if (value.Length > 0 && "=+-@＝＋－＠".Contains(value[0])) field = "'" + field;
            return "\"" + field.Replace("\"", "\"\"") + "\"";
        }
        var result = new StringBuilder();
        void Line(params string[] values) => result.AppendLine(string.Join(",", values.Select(Cell)));
        var period = L("ماه", "Month");
        Line(period, GroupTitle, Complete, Open, Totals);
        foreach (var group in Groups)
            Line(Name, group.Title, $"{group.Done}", $"{group.Total - group.Done}", $"{group.Total}");
        Line(Name, Totals, $"{Done}", $"{Total - Done}", $"{Total}");
        if (details)
        {
            result.AppendLine();
            Line(Day, Hour, TaskName, GroupTitle, Project, State);
            foreach (var e in Entries)
                Line(DayText(e.Day), e.Time, e.Title, e.Group, e.Project, e.Done ? Complete : Open);
        }
        return result.ToString();
    }

    public string Html(bool details)
    {
        static string E(string text) => WebUtility.HtmlEncode(text);
        string Num(int n) => n.ToString(CultureInfo.InvariantCulture);
        string heading = L("گزارش عملکرد ماهانه", "Monthly work report");
        string range = First.Global("d MMM yyyy") + " – " + End.AddDays(-1).Global("d MMM yyyy");
        var html = new StringBuilder($$"""
            <!doctype html><html lang="{{L("fa","en")}}" dir="{{L("rtl","ltr")}}"><head><meta charset="utf-8">
            <meta http-equiv="Content-Security-Policy" content="default-src 'none'; style-src 'unsafe-inline'">
            <title>Ruznegar · {{Name}}</title>
            <style>
            @page {size:A4; margin:15mm 15mm 17mm;
              @bottom-left {content:"RUZNEGAR    /    {{First.Global("yyyy-MM-dd")}}"; font:10px "Segoe UI";color:#577087}
              @bottom-right {direction:ltr;content:"\200E" counter(page) "\200E   /   \200E" counter(pages);font:11px "Segoe UI";color:#577087} }
            *{box-sizing:border-box;print-color-adjust:exact;-webkit-print-color-adjust:exact}
            body{margin:0 auto;max-width:184mm;color:#142e46;font:14px/1.65 "Segoe UI",Tahoma,sans-serif;font-variant-numeric:tabular-nums}
            header{border-radius:20px;padding:24px 26px;background:linear-gradient(115deg,#11273f,#194c62 70%,#12655e);color:white;display:flex;align-items:center;justify-content:space-between}
            header small{font-size:14px;color:#c1e9ed}h1{font-size:30px;margin:6px 0 0;line-height:1.35}
            .brand{text-align:left;direction:ltr;letter-spacing:3px;font-size:13px;font-weight:650;color:#a6f5dd}
            .dates{margin-top:12px;letter-spacing:0;font-size:12px;color:#fff;font-weight:400}
            section{display:flex;gap:12px;margin:17px 0 25px}
            article{flex:1;background:#edf3f8;border-radius:14px;padding:12px 16px;font-weight:500;white-space:nowrap;color:#35546b}
            article:first-child{color:#006956;background:#dff7ef}strong{font-size:24px;line-height:1.25;display:block;margin-top:3px}
            h2{margin:22px 0 10px;font-size:18px;break-after:avoid}
            table{width:100%;border-spacing:0;table-layout:fixed;font-size:13px}
            th{font-weight:600;background:#e6eef5;color:#324e6a}
            th,td{padding:8px 10px;text-align:start;overflow-wrap:anywhere;border-bottom:1px solid #dfe8ef}
            td bdi{unicode-bidi:isolate}tr{break-inside:avoid}tbody tr:nth-child(even){background:#f7fafc}
            .n{text-align:center}.yes{color:#00765c;font-weight:650}.pending{color:#805111}
            .bar{display:inline-block;width:49%;height:6px;margin-inline-start:8px;border-radius:8px;background:#d9e7ee;vertical-align:middle;overflow:hidden}
            .bar i{display:block;height:100%;background:#12a487}
            .sum td{background:#e7f6f3;font-weight:700;color:#0c6158}
            .log td{font-size:12px;padding:4px 8px}.log th{font-size:12px}
            .note{font-size:12px;color:#536d84;margin:10px 0;break-before:avoid}
            @media screen{body{padding:24px 8px} }
            </style></head><body>
            <header><div><small>{{heading}}</small><h1>{{Name}}</h1></div>
            <div class="brand">RUZNEGAR<div class="dates">{{range}}</div></div></header>
            <section><article>{{Complete}}<strong>{{Done}}</strong></article><article>{{Open}}<strong>{{Total-Done}}</strong></article>
            <article>{{L("کل کارها","Planned")}}<strong>{{Total}}</strong></article>
            <article>{{L("درصد انجام","Completion")}}<strong><bdi dir="ltr">{{Percent}}%</bdi></strong></article></section>
            <h2>{{L("خلاصه به تفکیک کار","Work by task group")}}</h2>
            <table><colgroup><col style="width:34%"><col style="width:15%"><col style="width:17%"><col style="width:12%"><col style="width:22%"></colgroup>
            <thead><tr><th>{{GroupTitle}}</th><th class="n">{{Complete}}</th><th class="n">{{Open}}</th>
            <th class="n">{{L("کل","Total")}}</th><th class="n">{{L("پیشرفت","Progress")}}</th></tr></thead><tbody>
            """);
        void Row(string title, int done, int total, string style)
        {
            var pct = Num(total == 0 ? 0 : (int)Math.Round(done * 100d / total));
            html.Append($"""
                <tr class="{style}"><td><bdi>{E(title)}</bdi></td><td class="yes n">{done}</td><td class="n">{total-done}</td><td class="n">{total}</td>
                <td class="n"><bdi dir="ltr">{pct}%</bdi><span class="bar"><i style="width:{pct}%"></i></span></td></tr>
                """);
        }
        foreach (var g in Groups) Row(g.Title, g.Done, g.Total, "");
        Row(Totals, Done, Total, "sum");
        html.Append("</tbody></table><p class=\"note\">").Append(L(
            "عدد انتهای عنوان در گروه‌بندی حذف شده است. هر تیک در تاریخ برنامه‌ریزی‌شدهٔ همان کار محاسبه می‌شود.",
            "Numbered tasks share a group. Each checkmark counts on the scheduled date.")).Append("</p>");
        if (details && Total > 0)
        {
            html.Append($"""
                <h2>{L("ریز کارهای ماه","Monthly activity")}</h2><table class="log">
                <colgroup><col style="width:18%"><col style="width:11%"><col style="width:34%"><col style="width:21%"><col style="width:16%"></colgroup>
                <thead><tr><th>{Day}</th><th>{Hour}</th><th>{TaskName}</th><th>{Project}</th><th>{State}</th></tr></thead><tbody>
                """);
            foreach (var e in Entries)
                html.Append($"""
                    <tr><td><bdi dir="ltr">{DayText(e.Day)}</bdi></td><td>{e.Time}</td><td><bdi>{E(e.Title)}</bdi></td>
                    <td><bdi>{(e.Project.Length == 0 ? "—" : E(e.Project))}</bdi></td>
                    <td class="{(e.Done ? "yes" : "pending")}">{(e.Done ? Complete : Open)}</td></tr>
                    """);
            html.Append("</tbody></table>");
        }
        return html.Append("</body></html>").ToString();
    }
}
