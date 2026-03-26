namespace NaukriScraper.API.Models;

public class ScrapeRequest
{
    public string? Keyword { get; set; }
    public string City { get; set; } = "delhi-ncr";
    public List<int> DepartmentIds { get; set; } = new();
    public List<int> IndustryIds { get; set; } = new();
    public List<int> WorkModeIds { get; set; } = new();
    public string? Experience { get; set; }
    public int Pages { get; set; } = 5;
    public bool FetchWebsite { get; set; }
    public bool FetchLinkedIn { get; set; }
    public bool FetchEmail { get; set; }
    public string? DirectUrl { get; set; }
}

public class JobResult
{
    public string JobTitle { get; set; } = "";
    public string Company { get; set; } = "";
    public string CompanyNaukriUrl { get; set; } = "";
    public string CompanyWebsite { get; set; } = "";
    public string LinkedIn { get; set; } = "";
    public string Email { get; set; } = "";
    public string Experience { get; set; } = "";
    public string Salary { get; set; } = "";
    public string Location { get; set; } = "";
    public string Skills { get; set; } = "";
    public string Rating { get; set; } = "";
    public string Posted { get; set; } = "";
    public string JobUrl { get; set; } = "";
}

public class ScrapeResponse
{
    public bool Success { get; set; }
    public int TotalJobs { get; set; }
    public string Message { get; set; } = "";
    public List<JobResult> Jobs { get; set; } = new();
}

public static class CityMap
{
    public static readonly Dictionary<string, string> Cities = new()
    {
        ["delhi-ncr"]  = "Delhi NCR",
        ["mumbai"]     = "Mumbai",
        ["bangalore"]  = "Bangalore",
        ["hyderabad"]  = "Hyderabad",
        ["pune"]       = "Pune",
        ["chennai"]    = "Chennai",
        ["kolkata"]    = "Kolkata",
        ["noida"]      = "Noida",
        ["gurgaon"]    = "Gurgaon",
        ["ahmedabad"]  = "Ahmedabad",
        ["india"]      = "Remote / PAN India",
    };
}

public static class FilterData
{
    public static readonly Dictionary<int, string> Departments = new()
    {
        [3]  = "Data Science & Analytics",
        [5]  = "UX, Design & Architecture",
        [8]  = "Engineering - Software",
        [15] = "IT & Information Security",
        [1]  = "Sales & Business Development",
        [2]  = "Marketing & Communication",
        [6]  = "Finance & Accounting",
        [7]  = "Human Resources",
        [9]  = "Project & Program Management",
        [10] = "Customer Success & Support",
        [12] = "Content & Editorial",
        [13] = "Legal & Regulatory",
    };

    public static readonly Dictionary<int, string> Industries = new()
    {
        [109] = "IT Services & Consulting",
        [74]  = "Software Product",
        [31]  = "BPM / BPO",
        [140] = "Recruitment / Staffing",
        [45]  = "Banking",
        [57]  = "Financial Services",
        [84]  = "Internet / E-Commerce",
        [160] = "Telecom",
        [68]  = "Healthcare",
        [127] = "EdTech",
    };

    public static readonly Dictionary<int, string> WorkModes = new()
    {
        [1] = "Work from Office",
        [2] = "Hybrid",
        [3] = "Remote",
    };

    public static readonly Dictionary<string, string> ExperienceOptions = new()
    {
        ["0to1"]  = "0 – 1 year",
        ["1to3"]  = "1 – 3 years",
        ["3to5"]  = "3 – 5 years",
        ["5to8"]  = "5 – 8 years",
        ["8to12"] = "8 – 12 years",
        ["12to20"]= "12+ years",
    };
}
