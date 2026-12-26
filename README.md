# Biblioteka video igara (Game Library)

Web aplikacija za katalog video igara sa recenzijama. Projekat iz predmeta Napredne baze podataka, baza: **MongoDB** (Atlas).

Stack: ASP.NET Core Web API (.NET), MongoDB.Driver, običan HTML/CSS/JS frontend.

## Model podataka

Jedna kolekcija `games`. Žanrovi, platforme i recenzije su ugrađeni u dokument igre, jer se uvek čitaju zajedno sa igrom.

```json
{
  "Title": "Hades",
  "Year": 2020,
  "Genres": ["roguelike", "akcija"],
  "Platforms": ["PC", "Switch"],
  "Reviews": [
    { "Author": "Mika", "Rating": 10, "Comment": "...", "CreatedAt": "..." }
  ]
}
```

## Funkcije

- Pretraga po nazivu, filter po žanru, platformi i minimalnoj proseku ocene
- Dodavanje, izmena i brisanje igre (izmena ne dira recenzije)
- Recenzije (ocena 1–10), jedna po autoru za jednu igru
- Top 5 najbolje ocenjenih igara (može po žanru)
- Prosečna ocena po žanru

## MongoDB operacije

| Šta | Kako |
|---|---|
| Dodavanje recenzije | `$push` u niz `Reviews` |
| Izmena igre | `$set` samo za naziv, godinu, žanrove, platforme |
| Filter po žanru/platformi | `AnyEq` (niz sadrži vrednost) |
| Pretraga po nazivu | regularni izraz, bez razlike u veličini slova |
| Prosek po žanru | agregacija `$unwind` → `$group` (`$avg`, `$sum`) → `$sort` |
| Top 5 | agregacija `$match` → `$project` (`$avg`, `$size`) → `$sort` → `$limit` |

HTTP kodovi: 400 neispravan unos, 404 igra ne postoji, 409 duplikat (naziv igre ili autor recenzije).

## Pokretanje

1. Napravi besplatan klaster na [MongoDB Atlas](https://www.mongodb.com/atlas).
2. U *Database Access* napravi korisnika sa lozinkom, a u *Network Access* dozvoli svoju IP adresu.
3. Iz *Connect → Drivers* kopiraj connection string.
4. U folderu `GameLibrary` postavi podatke u user-secrets (ne u kod):

```
dotnet user-secrets init
dotnet user-secrets set "MongoDb:ConnectionString" "<connection string>"
dotnet user-secrets set "MongoDb:Database" "gamelibrary"
```

5. Pokreni:

```
dotnet run
```

6. Otvori http://localhost:5165

Pri prvom pokretanju, ako je kolekcija prazna, aplikacija sama ubaci 14 igara iz `data/games.json`.

## Napomene

- Lozinka i connection string se nalaze samo u user-secrets, ne u repozitorijumu.
- Autor recenzije je samo ime (nema naloga), pa se ograničenje "jedna recenzija po autoru" oslanja na upisano ime.