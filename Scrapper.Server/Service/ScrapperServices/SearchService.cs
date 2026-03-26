using HtmlAgilityPack;
using Microsoft.AspNetCore.SignalR;
using NaukriScraper.API.Hubs;
using OpenQA.Selenium;
using System.Text.RegularExpressions;

namespace NaukriScraper.API.Services;

public interface ISearchService
{
    Task<string> FindWebsiteAsync(IWebDriver driver, string companyName, string sessionId);
    Task<string> FindLinkedInAsync(IWebDriver driver, string companyName, string sessionId);
    Task<string> ScrapeEmailsAsync(string websiteUrl, string sessionId);
}

public class SearchService : ISearchService
{
    private readonly IHubContext<ScrapeHub> _hub;

    private static readonly string[] SearchNoise =
    {
        "naukri.com","linkedin.com","google.com","bing.com",
        "glassdoor.com","ambitionbox.com","facebook.com","twitter.com",
        "instagram.com","youtube.com","wikipedia.org","indiamart.com",
        "justdial.com","zaubacorp.com","tofler.in","tracxn.com",
        "crunchbase.com","bloomberg.com","moneycontrol.com",
        "msn.com","microsoft.com","go.microsoft.com"
    };

    private static readonly string[] EmailNoise =
    {
        "example.com","domain.com","yourdomain","sentry.io",
        "w3.org","schema.org","placeholder"
    };

    public SearchService(IHubContext<ScrapeHub> hub) => _hub = hub;

    private Task Log(string sessionId, string msg) =>
        _hub.Clients.Group(sessionId).SendAsync("Log", msg);

    // ================= WEBSITE =================
    public async Task<string> FindWebsiteAsync(
        IWebDriver driver, string companyName, string sessionId)
    {
        var query = Uri.EscapeDataString($"{companyName} official website india");

        await Log(sessionId, $"      Bing -> {companyName}");

        driver.Navigate().GoToUrl($"https://www.bing.com/search?q={query}");
        await Task.Delay(Random.Shared.Next(5000, 10000));

        var result = ExtractUrlFromPage(driver.PageSource, companyName, false);

        if (!string.IsNullOrEmpty(result))
            await Log(sessionId, $"      Found: {result}");

        return result;
    }

    // ================= LINKEDIN =================
    public async Task<string> FindLinkedInAsync(
        IWebDriver driver, string companyName, string sessionId)
    {
        var query = Uri.EscapeDataString($"{companyName} linkedin company");

        await Log(sessionId, $"      Bing -> {companyName} LinkedIn");

        driver.Navigate().GoToUrl($"https://www.bing.com/search?q={query}");
        await Task.Delay(Random.Shared.Next(5000, 10000));

        var result = ExtractUrlFromPage(driver.PageSource, companyName, true);

        if (!string.IsNullOrEmpty(result))
            await Log(sessionId, $"      Found: {result}");

        return result;
    }

    // ================= STRICT EXTRACTION =================
    //private string ExtractUrlFromPage(string pageSource, string companyName, bool forLinkedIn)
    //{
    //    var doc = new HtmlDocument();
    //    doc.LoadHtml(pageSource);

    //    var candidates = new List<string>();

    //    var results = doc.DocumentNode.SelectNodes("//li[@class='b_algo']//h2/a");

    //    if (results != null)
    //    {
    //        foreach (var a in results)
    //        {
    //            var href = a.GetAttributeValue("href", "").Trim();

    //            if (string.IsNullOrEmpty(href) || !href.StartsWith("http"))
    //                continue;

    //            // LinkedIn case
    //            if (forLinkedIn)
    //            {
    //                if (href.Contains("linkedin.com/company"))
    //                    return CleanUrl(href);
    //                continue;
    //            }

    //            if (SearchNoise.Any(n => href.Contains(n)))
    //                continue;

    //            if (!IsValidBusinessUrl(href))
    //                continue;

    //            candidates.Add(href);
    //        }
    //    }

    //    // ✅ STRICT MATCH FIRST
    //    foreach (var url in candidates)
    //    {
    //        if (IsRelevantToCompany(url, companyName))
    //            return CleanUrl(url);
    //    }

    //    // ✅ ACRONYM / PARTIAL MATCH
    //    var clean = companyName.ToLower().Replace(" ", "");

    //    foreach (var url in candidates)
    //    {
    //        var host = GetDomain(url);

    //        if (host.Contains(clean.Substring(0, Math.Min(5, clean.Length))))
    //            return CleanUrl(url);
    //    }

    //    return "";
    //}

    private string ExtractUrlFromPage(string pageSource, string companyName, bool forLinkedIn)
    {
        var doc = new HtmlDocument();
        doc.LoadHtml(pageSource);

        var results = doc.DocumentNode.SelectNodes("//li[contains(@class,'b_algo')]//h2/a");

        if (results == null)
            return "";

        var candidates = new List<(int score, string url)>();

        var cleanName = Regex.Replace(companyName.ToLower(), @"[^a-z0-9]", "");

        foreach (var a in results)
        {
            var href = a.GetAttributeValue("href", "").Trim();

            if (string.IsNullOrEmpty(href) || !href.StartsWith("http"))
                continue;

            if (SearchNoise.Any(n => href.Contains(n)))
                continue;

            var score = 0;

            try
            {
                var uri = new Uri(href);
                var domain = uri.Host.ToLower().Replace("www.", "");
                var domainClean = Regex.Replace(domain, @"[^a-z0-9]", "");

                // 🔥 STRONG MATCH
                if (domainClean.Contains(cleanName))
                    score += 50;

                // 🔥 PARTIAL MATCH
                if (cleanName.Length > 5 && domainClean.Contains(cleanName.Substring(0, 5)))
                    score += 20;

                // 🔥 SHORT DOMAIN BONUS
                if (href.Length < 40)
                    score += 10;

                // 🔥 ROOT DOMAIN BONUS
                if (uri.AbsolutePath == "/" || string.IsNullOrEmpty(uri.AbsolutePath))
                    score += 10;

                // 🔥 COMMON TLD BONUS
                if (domain.EndsWith(".com") || domain.EndsWith(".in"))
                    score += 5;

                candidates.Add((score, href));
            }
            catch { }
        }

        if (candidates.Count == 0)
            return "";

        // ✅ PICK BEST MATCH
        var best = candidates.OrderByDescending(x => x.score).First();

        return CleanUrl(best.url);
    }

    // ================= MATCH LOGIC =================
    private static bool IsRelevantToCompany(string url, string companyName)
    {
        try
        {
            var host = new Uri(url).Host.ToLower();

            var clean = companyName.ToLower()
                .Replace(" ", "")
                .Replace(".", "")
                .Replace(",", "")
                .Replace("ltd", "")
                .Replace("limited", "")
                .Replace("pvt", "")
                .Replace("private", "")
                .Replace("inc", "")
                .Replace("corp", "");

            if (host.Contains(clean))
                return true;

            // Acronym match (TCS, HCL, etc.)
            var words = companyName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var acronym = string.Concat(words.Select(w => w[0])).ToLower();

            if (host.Contains(acronym))
                return true;

            return false;
        }
        catch
        {
            return false;
        }
    }

    private static bool IsValidBusinessUrl(string url)
    {
        var bad = new[]
        {
            "w3.org","schema.org","bing.com","google.com",
            "microsoft.com","youtube.com"
        };

        return !bad.Any(b => url.Contains(b));
    }

    private static string CleanUrl(string url)
    {
        try
        {
            var uri = new Uri(url);
            return $"{uri.Scheme}://{uri.Host}";
        }
        catch
        {
            return url;
        }
    }

    private static string GetDomain(string url)
    {
        try { return new Uri(url).Host.ToLower(); }
        catch { return ""; }
    }

    // ================= EMAIL =================
    public async Task<string> ScrapeEmailsAsync(string websiteUrl, string sessionId)
    {
        if (string.IsNullOrEmpty(websiteUrl)) return "";

        var emails = new HashSet<string>();

        using var client = new HttpClient();
        client.Timeout = TimeSpan.FromSeconds(8);

        var pages = new[]
        {
            websiteUrl,
            websiteUrl + "/contact",
            websiteUrl + "/about"
        };

        foreach (var page in pages)
        {
            try
            {
                var html = await client.GetStringAsync(page);

                var matches = Regex.Matches(
                    html,
                    @"[a-zA-Z0-9._%+\-]+@[a-zA-Z0-9.\-]+\.[a-zA-Z]{2,}"
                );

                foreach (Match m in matches)
                {
                    var email = m.Value.ToLower();

                    if (!EmailNoise.Any(n => email.Contains(n)))
                        emails.Add(email);
                }
            }
            catch { }
        }

        return string.Join(", ", emails.Take(5));
    }
}
