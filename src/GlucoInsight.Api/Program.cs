using GlucoInsight.Api.Features.Info;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();

var app = builder.Build();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

app.MapGet("/api/info", () => new ApiInfo(
        Name: "GlucoInsight",
        Version: typeof(Program).Assembly.GetName().Version?.ToString() ?? "unknown",
        Disclaimer: "Educational project. Synthetic data only. Not a clinical tool."))
    .WithName("GetApiInfo")
    .WithSummary("Basic information about the API.");

app.MapDefaultEndpoints();

app.Run();

/// <summary>Entry point; public so integration tests can reference it.</summary>
public partial class Program;
