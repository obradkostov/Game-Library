using GameLibrary.Models;
using MongoDB.Bson;
using MongoDB.Driver;
using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllers();

var client = new MongoClient(builder.Configuration["MongoDb:ConnectionString"]);
var db = client.GetDatabase(builder.Configuration["MongoDb:Database"]);
await db.RunCommandAsync((Command<BsonDocument>)"{ping:1}");   // proveri vezu pri startu
Console.WriteLine("Povezano na MongoDB");

var games = db.GetCollection<Game>("games");

if (await games.CountDocumentsAsync(_ => true) == 0)   // samo ako je kolekcija prazna
{
    var json = await File.ReadAllTextAsync(
        Path.Combine(builder.Environment.ContentRootPath, "data", "games.json"));
    var list = JsonSerializer.Deserialize<List<Game>>(
        json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
    await games.InsertManyAsync(list);
}
Console.WriteLine($"Igara u bazi: {await games.CountDocumentsAsync(_ => true)}");

builder.Services.AddSingleton(games);
var app = builder.Build();
app.UseDefaultFiles();
app.UseStaticFiles();
app.MapControllers();
app.Run();