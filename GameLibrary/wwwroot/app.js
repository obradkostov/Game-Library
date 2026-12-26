const $ = (id) => document.getElementById(id);

// Dozvoljeni žanrovi i platforme (isti spisak je i na serveru, u GamesController)
const GENRES = ["akcija", "avantura", "RPG", "roguelike", "metroidvania", "platformer", "puzzle",
  "simulacija", "sandbox", "preživljavanje", "strategija", "pucačina", "sport", "društvena"];
const PLATFORMS = ["PC", "PlayStation", "Xbox", "Switch", "Mobile"];

let games = [];            // trenutno prikazane igre
let editingId = null;      // null = nova igra, inače izmena
const openIds = new Set(); // igre kojima je otvoren panel sa recenzijama

// Poziv ka serveru; baci grešku sa porukom ako odgovor nije u redu
async function api(url, options) {
  const r = await fetch(url, options);
  const text = await r.text();
  if (!r.ok) throw new Error(text || "Greška " + r.status);
  return text ? JSON.parse(text) : null;
}

const json = (method, body) => ({
  method,
  headers: { "Content-Type": "application/json" },
  body: JSON.stringify(body),
});

// Tekst iz baze ubacujemo u HTML, pa ga prvo "očistimo"
const esc = (s) =>
  String(s).replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));

const average = (g) =>
  g.reviews.length ? (g.reviews.reduce((s, r) => s + r.rating, 0) / g.reviews.length).toFixed(1) : null;

// ---------- Prikaz liste igara ----------
function render() {
  $("list").innerHTML = games.length
    ? games.map(gameHtml).join("")
    : '<p class="muted">Nema igara za zadate uslove.</p>';
}

function gameHtml(g) {
  const avg = average(g);
  const open = openIds.has(g.id);
  return `
  <div class="game" data-id="${g.id}">
    <h3>${esc(g.title)} (${g.year})</h3>
    <div class="tags">${g.genres.map((x) => `<span>${esc(x)}</span>`).join("")}${g.platforms
      .map((x) => `<span>${esc(x)}</span>`)
      .join("")}</div>
    <div class="rating">${avg ? "★ " + avg + " / 10 (" + g.reviews.length + " recenzija)" : "Još nema recenzija"}</div>
    <div class="actions">
      <button data-act="reviews">Recenzije</button>
      <button data-act="edit">Izmeni</button>
      <button data-act="delete">Obriši</button>
    </div>
    <div class="reviews ${open ? "" : "hidden"}">
      ${g.reviews
        .map((r) => `<div class="review"><b>${esc(r.author)}</b> · ${r.rating}/10<br>${esc(r.comment)}</div>`)
        .join("")}
      <input class="rAuthor" placeholder="Tvoje ime">
      <select class="rRating">${[10, 9, 8, 7, 6, 5, 4, 3, 2, 1].map((n) => `<option>${n}</option>`).join("")}</select>
      <input class="rComment" placeholder="Komentar">
      <button data-act="addReview" class="primary">Dodaj recenziju</button>
    </div>
  </div>`;
}

// ---------- Učitavanje ----------
async function search() {
  const p = new URLSearchParams();
  if ($("search").value.trim()) p.set("search", $("search").value.trim());
  if ($("genre").value) p.set("genre", $("genre").value);
  if ($("platform").value) p.set("platform", $("platform").value);
  if ($("minRating").value) p.set("minRating", $("minRating").value);
  games = await api("/api/games?" + p);
  render();
}

async function loadStats() {
  const stats = await api("/api/games/stats");
  $("stats").innerHTML = stats
    .map((s) => `<div class="stat"><span>${esc(s.genre)}</span><span>${s.avgRating} (${s.reviewCount})</span></div>`)
    .join("");
}

async function loadTop() {
  const genre = $("topGenre").value;
  const top = await api("/api/games/top" + (genre ? "?genre=" + encodeURIComponent(genre) : ""));
  $("top").innerHTML = top.length
    ? top.map((t, i) => `<div class="stat"><span>${i + 1}. ${esc(t.title)}</span><span>${t.avgRating} (${t.reviewCount})</span></div>`).join("")
    : '<p class="muted">Nema ocenjenih igara.</p>';
}

// Osveži sve što zavisi od podataka
async function refresh() {
  await search();
  await loadStats();
  await loadTop();
}

// ---------- Forma za igru ----------
function boxesHtml(name, values) {
  return values.map((v) => `<label><input type="checkbox" name="${name}" value="${v}"> ${v}</label>`).join("");
}

const checked = (name) => [...document.querySelectorAll(`input[name=${name}]:checked`)].map((x) => x.value);

function setChecked(name, values) {
  document.querySelectorAll(`input[name=${name}]`).forEach((x) => (x.checked = values.includes(x.value)));
}

function clearForm() {
  editingId = null;
  $("formTitle").textContent = "Nova igra";
  $("title").value = "";
  $("year").value = "";
  setChecked("genre", []);
  setChecked("platform", []);
}

async function saveGame() {
  const game = {
    title: $("title").value.trim(),
    year: Number($("year").value),
    genres: checked("genre"),
    platforms: checked("platform"),
  };
  try {
    if (editingId) await api("/api/games/" + editingId, json("PUT", game));
    else await api("/api/games", json("POST", game));
    $("msg").textContent = "Sačuvana igra " + game.title + ".";
    clearForm();
    await refresh();
  } catch (e) {
    $("msg").textContent = e.message;
  }
}

// ---------- Akcije na kartici igre (jedan slušalac za sve dugmiće) ----------
$("list").addEventListener("click", async (e) => {
  const act = e.target.dataset.act;
  if (!act) return;
  const card = e.target.closest(".game");
  const id = card.dataset.id;
  const game = games.find((g) => g.id === id);

  if (act === "reviews") {
    openIds.has(id) ? openIds.delete(id) : openIds.add(id);
    card.querySelector(".reviews").classList.toggle("hidden");
  }

  if (act === "edit") {
    editingId = id;
    $("formTitle").textContent = "Izmena igre";
    $("title").value = game.title;
    $("year").value = game.year;
    setChecked("genre", game.genres);
    setChecked("platform", game.platforms);
    window.scrollTo({ top: 0, behavior: "smooth" });
  }

  if (act === "delete" && confirm("Da li ste sigurni da želite da obrišete igru " + game.title + "?")) {
    try {
      await api("/api/games/" + id, { method: "DELETE" });
      openIds.delete(id);
      $("msg").textContent = "Obrisana igra " + game.title + ".";
      await refresh();
    } catch (err) {
      alert(err.message);
    }
  }

  if (act === "addReview") {
    const review = {
      author: card.querySelector(".rAuthor").value.trim(),
      rating: Number(card.querySelector(".rRating").value),
      comment: card.querySelector(".rComment").value.trim(),
    };
    try {
      await api("/api/games/" + id + "/reviews", json("POST", review));
      openIds.add(id);
      await refresh();
    } catch (err) {
      alert(err.message);
    }
  }
});

// ---------- Pokretanje ----------
$("genre").innerHTML = '<option value="">Svi žanrovi</option>' + GENRES.map((g) => `<option>${g}</option>`).join("");
$("platform").innerHTML = '<option value="">Sve platforme</option>' + PLATFORMS.map((p) => `<option>${p}</option>`).join("");
$("genreBoxes").innerHTML = boxesHtml("genre", GENRES);
$("platformBoxes").innerHTML = boxesHtml("platform", PLATFORMS);
$("topGenre").innerHTML = '<option value="">Svi žanrovi</option>' + GENRES.map((g) => `<option>${g}</option>`).join("");
$("topGenre").onchange = loadTop;
$("find").onclick = search;
$("save").onclick = saveGame;
$("clear").onclick = clearForm;
refresh();

// godine: od sledeće godine unazad do 1970 (isto kao provera na serveru)
const thisYear = new Date().getFullYear();
let yearOptions = '<option value="">Godina</option>';
for (let y = thisYear + 1; y >= 1970; y--) yearOptions += `<option>${y}</option>`;
$("year").innerHTML = yearOptions;