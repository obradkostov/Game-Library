using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;

namespace GameLibrary.Models;

public class Review
{
    public string Author { get; set; } = "";
    public int Rating { get; set; }          // 1 do 10
    public string Comment { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class Game
{
    [BsonId]
    [BsonRepresentation(BsonType.ObjectId)]
    public string? Id { get; set; }
    public string Title { get; set; } = "";
    public int Year { get; set; }
    public List<string> Genres { get; set; } = new();
    public List<string> Platforms { get; set; } = new();
    public List<Review> Reviews { get; set; } = new();   // ugnježdene recenzije
}