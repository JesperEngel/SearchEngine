using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using global::Search.Core;
using Shared;
using Search.Api; // for DatabaseSqliteReader

var builder = WebApplication.CreateBuilder(args);

// DI
builder.Services.AddSingleton<IDatabase, DatabaseSqliteReader>();
builder.Services.AddSingleton<SearchLogic>();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// Health check
app.MapGet("/health", () => Results.Ok(new { status = "ok", db = Paths.SQLITE_DATABASE }));

// GET /search?q=energy meeting&topK=10
app.MapGet("/search", (string q, int? topK, SearchLogic logic) =>
{
    var terms = q.Split(' ', StringSplitOptions.RemoveEmptyEntries);
    var res = logic.Search(terms, topK ?? 10);
    return Results.Ok(res);
});

app.Run();
