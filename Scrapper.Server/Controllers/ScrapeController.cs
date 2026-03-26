using Microsoft.AspNetCore.Mvc;
using NaukriScraper.API.Models;
using NaukriScraper.API.Services;

namespace NaukriScraper.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ScrapeController : ControllerBase
{
    private readonly IScraperService _scraper;
    private readonly IExcelService   _excel;

    // In-memory session store (replace with Redis for multi-instance)
    private static readonly Dictionary<string, CancellationTokenSource> _sessions = new();
    private static readonly Dictionary<string, List<JobResult>> _results = new();

    public ScrapeController(IScraperService scraper, IExcelService excel)
    {
        _scraper = scraper;
        _excel   = excel;
    }

    // POST /api/scrape/start
    [HttpPost("start")]
    public IActionResult Start([FromBody] ScrapeRequest request)
    {
        var sessionId = Guid.NewGuid().ToString();
        var cts       = new CancellationTokenSource();
        _sessions[sessionId] = cts;

        // Run scraper in background — Angular gets live updates via SignalR
        _ = Task.Run(async () =>
        {
            try
            {
                var jobs = await _scraper.ScrapeAsync(request, sessionId, cts.Token);
                _results[sessionId] = jobs;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Scrape error [{sessionId}]: {ex.Message}");
            }
        });

        return Ok(new { sessionId });
    }

    // POST /api/scrape/stop/{sessionId}
    [HttpPost("stop/{sessionId}")]
    public IActionResult Stop(string sessionId)
    {
        if (_sessions.TryGetValue(sessionId, out var cts))
        {
            cts.Cancel();
            return Ok(new { message = "Stop requested" });
        }
        return NotFound();
    }

    // GET /api/scrape/results/{sessionId}
    [HttpGet("results/{sessionId}")]
    public IActionResult GetResults(string sessionId)
    {
        if (_results.TryGetValue(sessionId, out var jobs))
            return Ok(new ScrapeResponse
            {
                Success   = true,
                TotalJobs = jobs.Count,
                Jobs      = jobs
            });

        return NotFound(new { message = "Session not found or not completed yet" });
    }

    // GET /api/scrape/export/{sessionId}
    [HttpGet("export/{sessionId}")]
    public IActionResult Export(string sessionId)
    {
        if (!_results.TryGetValue(sessionId, out var jobs) || jobs.Count == 0)
            return NotFound(new { message = "No results found for this session" });

        var bytes    = _excel.GenerateExcel(jobs);
        var filename = $"naukri_jobs_{DateTime.Now:yyyyMMdd_HHmm}.xlsx";
        return File(bytes,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            filename);
    }

    // GET /api/scrape/filters
    [HttpGet("filters")]
    public IActionResult GetFilters() => Ok(new
    {
        cities      = CityMap.Cities,
        departments = FilterData.Departments,
        industries  = FilterData.Industries,
        workModes   = FilterData.WorkModes,
        experience  = FilterData.ExperienceOptions,
    });
}
