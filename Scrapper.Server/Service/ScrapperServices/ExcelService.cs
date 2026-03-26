using ClosedXML.Excel;
using NaukriScraper.API.Models;

namespace NaukriScraper.API.Services;

public interface IExcelService
{
    byte[] GenerateExcel(List<JobResult> jobs);
}

public class ExcelService : IExcelService
{
    private static readonly string[] Columns =
    {
        "Job Title", "Company", "Company URL", "Company Website",
        "Email", "Experience", "Salary", "Location", "Skills",
        "Rating", "Posted", "Job URL", "LinkedIn"
    };

    public byte[] GenerateExcel(List<JobResult> jobs)
    {
        using var wb = new XLWorkbook();
        var ws = wb.Worksheets.Add("Jobs");

        // ── Header row ──
        for (int c = 0; c < Columns.Length; c++)
        {
            var cell = ws.Cell(1, c + 1);
            cell.Value = Columns[c];
            cell.Style.Font.Bold    = true;
            cell.Style.Font.FontColor = XLColor.White;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#1F4E79");
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        }

        ws.Row(1).Height = 22;

        // ── Data rows ──
        for (int r = 0; r < jobs.Count; r++)
        {
            var job = jobs[r];
            var row = r + 2;
            var isAlt = r % 2 == 1;

            var values = new[]
            {
                job.JobTitle, job.Company, job.CompanyNaukriUrl, job.CompanyWebsite,
                job.Email, job.Experience, job.Salary, job.Location, job.Skills,
                job.Rating, job.Posted, job.JobUrl, job.LinkedIn
            };

            for (int c = 0; c < values.Length; c++)
            {
                var cell = ws.Cell(row, c + 1);
                var val  = values[c] ?? "";

                // Make URL columns hyperlinks
                bool isUrl = c is 2 or 3 or 11 or 12;
                if (isUrl && !string.IsNullOrEmpty(val))
                {
                    cell.Value = "Open Link";
                    cell.SetHyperlink(new XLHyperlink(val));
                    cell.Style.Font.FontColor = XLColor.FromHtml("#0563C1");
                    cell.Style.Font.Underline = XLFontUnderlineValues.Single;
                }
                else
                {
                    cell.Value = val;
                }

                cell.Style.Font.FontSize = 10;
                if (isAlt)
                    cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#EEF3FA");
            }
        }

        // ── Column widths ──
        int[] widths = { 35, 25, 14, 28, 28, 14, 18, 22, 40, 10, 14, 14, 14 };
        for (int c = 0; c < widths.Length; c++)
            ws.Column(c + 1).Width = widths[c];

        ws.SheetView.FreezeRows(1);
        ws.AutoFilter.IsEnabled = true;
        ws.AutoFilter.Range     = ws.RangeUsed();

        // ── Summary sheet ──
        var ws2 = wb.Worksheets.Add("Summary");
        ws2.Cell("A1").Value = "Total Jobs Scraped";
        ws2.Cell("B1").Value = jobs.Count;
        ws2.Cell("A1").Style.Font.Bold = true;

        ws2.Cell("A3").Value = "Top Companies";
        ws2.Cell("B3").Value = "Jobs";
        ws2.Cell("D3").Value = "Top Locations";
        ws2.Cell("E3").Value = "Jobs";

        foreach (var h in new[] { "A3", "B3", "D3", "E3" })
            ws2.Cell(h).Style.Font.Bold = true;

        var topCo = jobs
            .Where(j => !string.IsNullOrEmpty(j.Company))
            .GroupBy(j => j.Company)
            .OrderByDescending(g => g.Count())
            .Take(15).ToList();

        for (int i = 0; i < topCo.Count; i++)
        {
            ws2.Cell(i + 4, 1).Value = topCo[i].Key;
            ws2.Cell(i + 4, 2).Value = topCo[i].Count();
        }

        var topLoc = jobs
            .Where(j => !string.IsNullOrEmpty(j.Location))
            .GroupBy(j => j.Location)
            .OrderByDescending(g => g.Count())
            .Take(10).ToList();

        for (int i = 0; i < topLoc.Count; i++)
        {
            ws2.Cell(i + 4, 4).Value = topLoc[i].Key;
            ws2.Cell(i + 4, 5).Value = topLoc[i].Count();
        }

        ws2.Column(1).Width = 30;
        ws2.Column(4).Width = 30;

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        return ms.ToArray();
    }
}
