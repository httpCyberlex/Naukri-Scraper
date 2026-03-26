using Microsoft.AspNetCore.SignalR;
using NaukriScraper.API.Hubs;
using NaukriScraper.API.Models;
using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;
using OpenQA.Selenium.Support.UI;
using HtmlAgilityPack;

namespace NaukriScraper.API.Services;

public interface IScraperService
{
    Task<List<JobResult>> ScrapeAsync(
        ScrapeRequest request,
        string sessionId,
        CancellationToken ct);
}

public class ScraperService : IScraperService
{
    private readonly IHubContext<ScrapeHub> _hub;
    private readonly ISearchService _search;

    private static readonly string[] NoiseDomains =
    {
        "naukri.com", "linkedin.com", "google.com", "bing.com",
        "glassdoor.com", "ambitionbox.com", "facebook.com", "twitter.com",
        "instagram.com", "youtube.com", "wikipedia.org",
    };

    public ScraperService(IHubContext<ScrapeHub> hub, ISearchService search)
    {
        _hub    = hub;
        _search = search;
    }

    // ── Send log message to Angular via SignalR ──
    private Task Log(string sessionId, string msg) =>
        _hub.Clients.Group(sessionId).SendAsync("Log", msg);

    private Task Status(string sessionId, string msg) =>
        _hub.Clients.Group(sessionId).SendAsync("Status", msg);

    // ── Build Naukri search URL from request ──
    private static string BuildUrl(ScrapeRequest req, int page)
    {
        var keyword  = req.Keyword?.Trim().ToLower().Replace(" ", "-");
        var baseUrl  = string.IsNullOrEmpty(keyword)
            ? $"https://www.naukri.com/jobs-in-{req.City}"
            : $"https://www.naukri.com/{keyword}-jobs-in-{req.City}";

        var @params = new List<string>();
        foreach (var d in req.DepartmentIds) @params.Add($"functionAreaIdGid={d}");
        foreach (var i in req.IndustryIds)   @params.Add($"industryTypeIdGid={i}");
        foreach (var w in req.WorkModeIds)   @params.Add($"wfhType={w}");
        if (!string.IsNullOrEmpty(req.Experience)) @params.Add($"experience={req.Experience}");
        if (page > 1) @params.Add($"pageNo={page}");

        return @params.Count > 0
            ? $"{baseUrl}?{string.Join("&", @params)}"
            : baseUrl;
    }

    private static IWebDriver CreateDriver()
    {
        var options = new ChromeOptions();

        options.AddArgument("--start-maximized");
        options.AddArgument("--disable-blink-features=AutomationControlled");
        options.AddArgument("--disable-infobars");
        options.AddArgument("--disable-extensions");
        options.AddArgument("--no-sandbox");
        options.AddArgument("--disable-dev-shm-usage");
        options.AddArgument("--lang=en-US");

        // ✅ FAKE REAL USER AGENT
        options.AddArgument(
            "user-agent=Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/120 Safari/537.36"
        );

        // ✅ REMOVE "Chrome is controlled" banner
        options.AddExcludedArgument("enable-automation");
        options.AddAdditionalOption("useAutomationExtension", false);

        new WebDriverManager.DriverManager().SetUpDriver(
            new WebDriverManager.DriverConfigs.Impl.ChromeConfig(),
            WebDriverManager.Helpers.VersionResolveStrategy.MatchingBrowser
        );

        var driver = new ChromeDriver(options);

        // ✅ VERY IMPORTANT — HIDE WEBDRIVER FLAG
        ((IJavaScriptExecutor)driver).ExecuteScript(
            "Object.defineProperty(navigator, 'webdriver', {get: () => undefined})"
        );

        return driver;
    }

    //private static IWebDriver CreateDriver()
    //{
    //    var options = new ChromeOptions();

    //    options.AddArgument("--start-maximized");
    //    options.AddArgument("--disable-gpu");
    //    options.AddArgument("--no-sandbox");
    //    options.AddArgument("--disable-dev-shm-usage");

    //    // 🔥 AUTO MATCH CHROME VERSION
    //    new WebDriverManager.DriverManager().SetUpDriver(
    //        new WebDriverManager.DriverConfigs.Impl.ChromeConfig(),
    //        WebDriverManager.Helpers.VersionResolveStrategy.MatchingBrowser
    //    );

    //    var driver = new ChromeDriver(options);
    //    return driver;
    //}

    // ── Main scrape entry point ──
    public async Task<List<JobResult>> ScrapeAsync(
        ScrapeRequest request, string sessionId, CancellationToken ct)
    {
        await Log(sessionId, "Launching Chrome browser...");
        var driver = CreateDriver();
        var jobs   = new List<JobResult>();

        try
        {
            // ── Phase 1: Scrape listing pages ──
            for (int page = 1; page <= request.Pages; page++)
            {
                if (ct.IsCancellationRequested) break;

                var url = string.IsNullOrEmpty(request.DirectUrl)
                    ? BuildUrl(request, page)
                    : (page == 1 ? request.DirectUrl
                        : request.DirectUrl + (request.DirectUrl.Contains('?') ? "&" : "?") + $"pageNo={page}");

                await Log(sessionId, $"\nPage {page}/{request.Pages}");
                await Status(sessionId, $"Scraping page {page}/{request.Pages}...");

                var pageJobs = await ScrapePage(driver, url, sessionId);
                jobs.AddRange(pageJobs);

                await Log(sessionId, $"  Total collected: {jobs.Count} jobs");
            }

            // ── Phase 2: Enrich with website / LinkedIn / email ──
            bool needsEnrich = request.FetchWebsite || request.FetchLinkedIn || request.FetchEmail;
            if (needsEnrich && !ct.IsCancellationRequested)
            {
                var seen = new Dictionary<string, (string website, string linkedin, string email)>(
                    StringComparer.OrdinalIgnoreCase);

                var what = new List<string>();
                if (request.FetchWebsite)  what.Add("Website");
                if (request.FetchLinkedIn) what.Add("LinkedIn");
                if (request.FetchEmail)    what.Add("Email");
                await Log(sessionId, $"\nFetching {string.Join(", ", what)} for unique companies...");

                for (int i = 0; i < jobs.Count; i++)
                {
                    if (ct.IsCancellationRequested) break;

                    var job = jobs[i];
                    var co  = job.Company;
                    if (string.IsNullOrEmpty(co)) continue;

                    await Status(sessionId, $"[{i+1}/{jobs.Count}] {co}");
                    await Log(sessionId, $"  [{i+1}/{jobs.Count}] {co}");

                    if (seen.TryGetValue(co, out var cached))
                    {
                        if (request.FetchWebsite)  job.CompanyWebsite = cached.website;
                        if (request.FetchLinkedIn) job.LinkedIn        = cached.linkedin;
                        if (request.FetchEmail)    job.Email           = cached.email;
                        await Log(sessionId, "    cached");
                        continue;
                    }

                    string website  = "";
                    string linkedin = "";
                    string email    = "";

                    if (request.FetchWebsite)
                    {
                        website = await _search.FindWebsiteAsync(driver, co, sessionId);
                        job.CompanyWebsite = website;
                        await Log(sessionId, $"    Website : {(string.IsNullOrEmpty(website) ? "not found" : website)}");
                        await Task.Delay(Random.Shared.Next(7000, 10000));
                    }

                    if (request.FetchLinkedIn)
                    {
                        linkedin = await _search.FindLinkedInAsync(driver, co, sessionId);
                        job.LinkedIn = linkedin;
                        await Log(sessionId, $"    LinkedIn: {(string.IsNullOrEmpty(linkedin) ? "not found" : linkedin)}");
                        await Task.Delay(Random.Shared.Next(7000, 10000));
                    }

                    if (request.FetchEmail && !string.IsNullOrEmpty(website))
                    {
                        email = await _search.ScrapeEmailsAsync(website, sessionId);
                        job.Email = email;
                        await Log(sessionId, $"    Email   : {(string.IsNullOrEmpty(email) ? "not found" : email)}");
                        await Task.Delay(Random.Shared.Next(7000, 10000));
                    }

                    seen[co] = (website, linkedin, email);
                    await Task.Delay(Random.Shared.Next(2000, 4000));
                }
            }
        }
        catch (Exception ex)
        {
            await Log(sessionId, $"ERROR: {ex}");
            throw;
        }
        finally
        {
            driver.Quit();
        }

        return jobs;
    }

    // ── Scrape one Naukri results page ──
    private async Task<List<JobResult>> ScrapePage(
        IWebDriver driver, string url, string sessionId)
    {
        driver.Navigate().GoToUrl(url);
        await Task.Delay(3000);

        // Scroll to trigger lazy loading
        for (int i = 0; i < 3; i++)
        {
            ((IJavaScriptExecutor)driver).ExecuteScript("window.scrollBy(0, 600)");
            await Task.Delay(600);
        }

        var html = driver.PageSource;
        var doc  = new HtmlDocument();
        doc.LoadHtml(html);

        // Naukri job cards
        var cards = doc.DocumentNode.SelectNodes(
            "//article[contains(@class,'jobTuple')] | //div[contains(@class,'jobTuple')] | //div[contains(@class,'job-tuple')]"
        );

        if (cards == null)
        {
            await Log(sessionId, "  No cards found on this page");
            return new();
        }

        await Log(sessionId, $"  Found {cards.Count} cards");

        var results = new List<JobResult>();
        foreach (var card in cards)
        {
            var job = ExtractCard(card);
            if (job != null) results.Add(job);
        }
        return results;
    }

    // ── Extract data from a single job card ──
    private static JobResult? ExtractCard(HtmlNode card)
    {
        string Safe(string xpath)
        {
            try
            {
                var node = card.SelectSingleNode(xpath);
                return node?.InnerText.Trim() ?? "";
            }
            catch { return ""; }
        }

        string SafeAttr(string xpath, string attr)
        {
            try
            {
                var node = card.SelectSingleNode(xpath);
                return node?.GetAttributeValue(attr, "") ?? "";
            }
            catch { return ""; }
        }

        var jobUrl = SafeAttr(".//a[contains(@class,'title')]", "href")
                   + SafeAttr(".//a[contains(@class,'title')]", "href");
        if (string.IsNullOrEmpty(jobUrl))
            jobUrl = SafeAttr(".//a", "href");

        var title = Safe(".//a[contains(@class,'title')]");
        if (string.IsNullOrEmpty(title) && string.IsNullOrEmpty(jobUrl))
            return null;

        // Skills/tags
        var skillNodes = card.SelectNodes(".//ul[contains(@class,'tag')]//li | .//li[contains(@class,'tag')]");
        var skills = skillNodes != null
            ? string.Join(", ", skillNodes.Select(n => n.InnerText.Trim()).Where(s => !string.IsNullOrEmpty(s)))
            : "";

        // Posted date — try multiple selectors
        var posted =
            Safe(".//span[contains(@class,'job-post-day')]")
            .Or(Safe(".//span[contains(@class,'postDay')]"))
            .Or(Safe(".//span[contains(@class,'type-dt-3')]"))
            .Or(Safe(".//time"));

        return new JobResult
        {
            JobTitle        = title,
            Company         = Safe(".//a[contains(@class,'subTitle')] | .//a[contains(@class,'comp-name')] | .//span[contains(@class,'comp-name')]"),
            CompanyNaukriUrl= SafeAttr(".//a[contains(@class,'subTitle')] | .//a[contains(@class,'comp-name')]", "href"),
            Experience      = Safe(".//span[contains(@class,'exp')] | .//li[contains(@class,'exp')] | .//span[@class='expwdth']"),
            Salary          = Safe(".//span[contains(@class,'sal')] | .//li[contains(@class,'sal')]"),
            Location        = Safe(".//span[contains(@class,'loc')] | .//li[contains(@class,'location')]"),
            Rating          = Safe(".//span[contains(@class,'rating')]"),
            Skills          = skills,
            Posted          = posted,
            JobUrl          = jobUrl,
        };
    }

    // ── Create headless Chrome driver ──
    //private static IWebDriver CreateDriver()
    //{
    //    var options = new ChromeOptions();
    //    options.AddArgument("--start-maximized");
    //    options.AddArgument("--disable-blink-features=AutomationControlled");
    //    options.AddExcludedArgument("enable-automation");
    //    options.AddAdditionalOption("useAutomationExtension", false);
    //    // For server deployment — uncomment headless:
    //    // options.AddArgument("--headless=new");
    //    // options.AddArgument("--no-sandbox");
    //    // options.AddArgument("--disable-dev-shm-usage");

    //    new WebDriverManager.DriverManager().SetUpDriver(
    //        new WebDriverManager.DriverConfigs.Impl.ChromeConfig());

    //    var driver = new ChromeDriver(options);
    //    ((IJavaScriptExecutor)driver).ExecuteScript(
    //        "Object.defineProperty(navigator, 'webdriver', {get: () => undefined})");
    //    return driver;
    //}
}

// ── Extension for null-coalescing empty strings ──
public static class StringExtensions
{
    public static string Or(this string a, string b) =>
        string.IsNullOrEmpty(a) ? b : a;
}
