using NaukriScraper.API.Hubs;
using NaukriScraper.API.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();   
builder.Services.AddSwaggerGen();             

builder.Services.AddSignalR();
builder.Services.AddScoped<IScraperService, ScraperService>();
builder.Services.AddScoped<ISearchService, SearchService>();
builder.Services.AddScoped<IExcelService, ExcelService>();
builder.Services.AddHttpClient();

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAngular", policy =>
        policy.WithOrigins(
            "http://localhost:4200",
            "https://your-angular-app.azurestaticapps.net"  // replace with your deployed URL
        )
        .AllowAnyHeader()
        .AllowAnyMethod()
        .AllowCredentials());
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("AllowAngular");
app.UseAuthorization();
app.MapControllers();
app.MapHub<ScrapeHub>("/hubs/scrape");

app.Run();
