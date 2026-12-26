using System.Text.RegularExpressions;
using GameLibrary.Models;
using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson;
using MongoDB.Driver;

namespace GameLibrary.Controllers;

[ApiController]
[Route("api/games")]
public class GamesController(IMongoCollection<Game> games) : ControllerBase
{
    static readonly string[] AllowedGenres =
    {
        "akcija",
        "avantura",
        "RPG",
        "roguelike",
        "metroidvania",
        "platformer",
        "puzzle",
        "simulacija",
        "sandbox",
        "preživljavanje",
        "strategija",
        "pucačina",
        "sport",
        "društvena",
    };
    static readonly string[] AllowedPlatforms = { "PC", "PlayStation", "Xbox", "Switch", "Mobile" };

    static string? Validate(Game game)
    {
        if (string.IsNullOrWhiteSpace(game.Title))
            return "Naziv je obavezan";
        if (game.Year < 1970 || game.Year > DateTime.UtcNow.Year + 1)
            return "Godina nije ispravna";
        if (game.Genres.Count == 0 || game.Genres.Any(x => !AllowedGenres.Contains(x)))
            return "Izaberi žanrove sa liste";
        if (game.Platforms.Count == 0 || game.Platforms.Any(x => !AllowedPlatforms.Contains(x)))
            return "Izaberi platforme sa liste";
        return null; // sve je u redu
    }

    [HttpGet]
    public async Task<List<Game>> GetAll(
        string? genre,
        string? platform,
        double? minRating,
        string? search
    )
    {
        var filter = Builders<Game>.Filter.Empty;
        if (!string.IsNullOrWhiteSpace(genre))
            filter &= Builders<Game>.Filter.AnyEq(g => g.Genres, genre); // niz sadrži žanr
        if (!string.IsNullOrWhiteSpace(platform))
            filter &= Builders<Game>.Filter.AnyEq(g => g.Platforms, platform);
        if (!string.IsNullOrWhiteSpace(search))
            filter &= Builders<Game>.Filter.Regex(
                g => g.Title,
                new BsonRegularExpression(Regex.Escape(search), "i")
            ); // sadrži tekst, bez razlike u slovima

        var list = await games.Find(filter).ToListAsync();

        if (minRating != null)
            list = list.Where(g =>
                    g.Reviews.Count > 0 && g.Reviews.Average(r => r.Rating) >= minRating
                )
                .ToList();
        return list;
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<Game>> Get(string id)
    {
        var game = await games.Find(g => g.Id == id).FirstOrDefaultAsync();
        return game is null ? NotFound() : game;
    }

    [HttpPost]
    public async Task<IActionResult> Create(Game game)
    {
        var error = Validate(game);
        if (error != null)
            return BadRequest(error);
        if (await games.Find(g => g.Title == game.Title).AnyAsync())
            return Conflict("Igra sa tim nazivom već postoji");

        game.Id = null; // id pravi baza
        game.Reviews = new(); // nova igra nema recenzije
        await games.InsertOneAsync(game);
        return Ok(game);
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> Update(string id, Game game)
    {
        var error = Validate(game);
        if (error != null)
            return BadRequest(error);

        var update = Builders<Game>
            .Update.Set(g => g.Title, game.Title)
            .Set(g => g.Year, game.Year)
            .Set(g => g.Genres, game.Genres)
            .Set(g => g.Platforms, game.Platforms); // recenzije ostaju netaknute

        var result = await games.UpdateOneAsync(g => g.Id == id, update);
        return result.MatchedCount == 0 ? NotFound() : Ok();
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> Delete(string id)
    {
        var result = await games.DeleteOneAsync(g => g.Id == id);
        return result.DeletedCount == 0 ? NotFound() : Ok();
    }

    [HttpPost("{id}/reviews")]
    public async Task<IActionResult> AddReview(string id, Review review)
    {
        if (string.IsNullOrWhiteSpace(review.Author))
            return BadRequest("Autor je obavezan");
        if (review.Rating < 1 || review.Rating > 10)
            return BadRequest("Ocena mora biti od 1 do 10");

        review.CreatedAt = DateTime.UtcNow;
        review.Author = review.Author.Trim();

        var game = await games.Find(g => g.Id == id).FirstOrDefaultAsync();
        if (game == null)
            return NotFound();

        if (
            game.Reviews.Any(r =>
                string.Equals(r.Author, review.Author, StringComparison.OrdinalIgnoreCase)
            )
        )
            return Conflict("Taj autor je već ocenio ovu igru");
        var update = Builders<Game>.Update.Push(g => g.Reviews, review); // doda element u niz
        var result = await games.UpdateOneAsync(g => g.Id == id, update);
        return result.MatchedCount == 0 ? NotFound() : Ok();
    }

    [HttpGet("stats")]
    public async Task<List<GenreStat>> Stats()
    {
        var pipeline = new[]
        {
            new BsonDocument("$unwind", "$Genres"),
            new BsonDocument("$unwind", "$Reviews"),
            new BsonDocument(
                "$group",
                new BsonDocument
                {
                    { "_id", "$Genres" },
                    { "avgRating", new BsonDocument("$avg", "$Reviews.Rating") },
                    { "reviewCount", new BsonDocument("$sum", 1) },
                }
            ),
            new BsonDocument("$sort", new BsonDocument("avgRating", -1)),
        };

        var docs = await games.Aggregate<BsonDocument>(pipeline).ToListAsync();
        return docs.Select(d => new GenreStat(
                d["_id"].AsString,
                Math.Round(d["avgRating"].ToDouble(), 2),
                d["reviewCount"].AsInt32
            ))
            .ToList();
    }

    [HttpGet("top")]
    public async Task<List<TopGame>> Top(string? genre)
    {
        var match = new BsonDocument("Reviews.0", new BsonDocument("$exists", true));
        if (genre != null)
            match.Add("Genres", genre);

        var pipeline = new[]
        {
            // samo igre koje imaju bar jednu recenziju
            new BsonDocument("$match", match),
            new BsonDocument(
                "$project",
                new BsonDocument
                {
                    { "Title", 1 },
                    { "avgRating", new BsonDocument("$avg", "$Reviews.Rating") },
                    { "reviewCount", new BsonDocument("$size", "$Reviews") },
                }
            ),
            new BsonDocument(
                "$sort",
                new BsonDocument { { "avgRating", -1 }, { "reviewCount", -1 } }
            ),
            new BsonDocument("$limit", 5),
        };

        var docs = await games.Aggregate<BsonDocument>(pipeline).ToListAsync();
        return docs.Select(d => new TopGame(
                d["Title"].AsString,
                Math.Round(d["avgRating"].ToDouble(), 2),
                d["reviewCount"].AsInt32
            ))
            .ToList();
    }
}

public record GenreStat(string Genre, double AvgRating, int ReviewCount);

public record TopGame(string Title, double AvgRating, int ReviewCount);
