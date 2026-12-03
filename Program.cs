using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http.HttpResults;
using NegozioVestiti.Models;
using NegozioVestiti.Services;

const string ErroreGenere = "Genere non valido. Usa 'uomo' o 'donna'.";
const string ErroreReparto = "Reparto non valido. Usa 'abbigliamento', 'calzature' o 'accessori'.";

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();

// Gli enum (Uomo, Donna, Abbigliamento...) vengono letti e scritti come testo nel JSON
builder.Services.ConfigureHttpJsonOptions(o =>
    o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddCors(options =>
{
    options.AddPolicy("WebClient", policy =>
        policy.SetIsOriginAllowed(origin =>
            {
                var uri = new Uri(origin);
                return uri.Host is "localhost" or "127.0.0.1";
            })
            .AllowAnyHeader()
            .AllowAnyMethod());
});

builder.Services.AddSingleton<ProdottoStore>();
builder.Services.AddSingleton<OrdineStore>();

var app = builder.Build();

app.UseCors("WebClient");

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.MapGet("/", () => "Server della maison attivo!");

// ---------------------------------------------------------------
// CATALOGO: Genere -> Reparto -> Categoria
// ---------------------------------------------------------------
var catalogo = app.MapGroup("/catalogo");

// GET /catalogo/uomo
// Menu di navigazione: reparti, categorie e numero di prodotti
catalogo.MapGet("/{genere}", (string genere, ProdottoStore store) =>
{
    if (!TryGenere(genere, out var g)) return Results.BadRequest(ErroreGenere);
    return Results.Ok(store.GetMenu(g));
});

// GET /catalogo/uomo/abbigliamento?collezione=Cashmere&ordina=prezzo-desc
catalogo.MapGet("/{genere}/{reparto}", (string genere, string reparto,
    [AsParameters] FiltroProdotti filtro, ProdottoStore store) =>
{
    if (!TryGenere(genere, out var g)) return Results.BadRequest(ErroreGenere);
    if (!TryReparto(reparto, out var r)) return Results.BadRequest(ErroreReparto);

    return Results.Ok(store.GetTutti(g, r, null, filtro));
});

// GET /catalogo/uomo/abbigliamento/giacche-e-blazer
catalogo.MapGet("/{genere}/{reparto}/{categoria}", (string genere, string reparto, string categoria,
    [AsParameters] FiltroProdotti filtro, ProdottoStore store) =>
{
    if (!TryGenere(genere, out var g)) return Results.BadRequest(ErroreGenere);
    if (!TryReparto(reparto, out var r)) return Results.BadRequest(ErroreReparto);

    var slug = categoria.Trim().ToLowerInvariant();
    if (!CatalogoMenu.Esiste(g, r, slug))
        return Results.NotFound($"La categoria '{categoria}' non esiste in {g}/{r}.");

    return Results.Ok(store.GetTutti(g, r, slug, filtro));
});

// ---------------------------------------------------------------
// COLLEZIONI e NUOVI ARRIVI
// ---------------------------------------------------------------

// GET /collezioni   oppure   /collezioni?genere=donna
app.MapGet("/collezioni", (string? genere, ProdottoStore store) =>
{
    if (genere is null) return Results.Ok(store.GetCollezioni());
    if (!TryGenere(genere, out var g)) return Results.BadRequest(ErroreGenere);
    return Results.Ok(store.GetCollezioni(g));
});

// GET /nuovi-arrivi   oppure   /nuovi-arrivi?genere=uomo
app.MapGet("/nuovi-arrivi", (string? genere, ProdottoStore store) =>
{
    Genere? g = null;
    if (genere is not null)
    {
        if (!TryGenere(genere, out var parsed)) return Results.BadRequest(ErroreGenere);
        g = parsed;
    }

    return Results.Ok(store.GetTutti(g, null, null,
        new FiltroProdotti(null, null, null, null, null, true, "novita")));
});

// ---------------------------------------------------------------
// PRODOTTI: gestione (CRUD)
// ---------------------------------------------------------------
var prodotti = app.MapGroup("/prodotti");

prodotti.MapGet("/", ([AsParameters] FiltroProdotti filtro, ProdottoStore store) =>
    store.GetTutti(null, null, null, filtro));

prodotti.MapGet("/{id:int}", (int id, ProdottoStore store) =>
    store.GetPerId(id) is { } p ? Results.Ok(p) : Results.NotFound());

prodotti.MapPost("/", (ProdottoInput input, ProdottoStore store) =>
{
    var errore = Valida(input);
    if (errore is not null) return Results.BadRequest(errore);

    var creato = store.Aggiungi(input);
    return Results.Created($"/prodotti/{creato.Id}", creato);
});

prodotti.MapPut("/{id:int}", Results<Ok<Prodotto>, BadRequest<string>, NotFound> (
    int id, ProdottoInput input, ProdottoStore store) =>
{
    var errore = Valida(input);
    if (errore is not null) return TypedResults.BadRequest(errore);

    return store.Aggiorna(id, input) is { } p
        ? TypedResults.Ok(p)
        : TypedResults.NotFound();
})
.WithName("UpdateProdotto")
.WithSummary("Aggiorna un prodotto")
.WithDescription("Sostituisce i dati del prodotto indicato, verificando i campi e la categoria.")
.Produces<Prodotto>(StatusCodes.Status200OK)
.Produces<string>(StatusCodes.Status400BadRequest)
.Produces(StatusCodes.Status404NotFound);

prodotti.MapDelete("/{id:int}", Results<NoContent, NotFound> (int id, ProdottoStore store) =>
    store.Elimina(id)
        ? TypedResults.NoContent()
        : TypedResults.NotFound())
.WithName("DeleteProdotto")
.WithSummary("Elimina un prodotto")
.WithDescription("Elimina il prodotto indicato dal catalogo.")
.Produces(StatusCodes.Status204NoContent)
.Produces(StatusCodes.Status404NotFound);

// ---------------------------------------------------------------
// ORDINI
// ---------------------------------------------------------------
var ordini = app.MapGroup("/ordini");

ordini.MapPost("/", async Task<Results<Created<OrdineResponse>, BadRequest<string>, NotFound<string>, Conflict<string>>> (
    OrdineInput input, OrdineStore store, CancellationToken cancellationToken) =>
{
    var risultato = await store.CreaAsync(input, cancellationToken);
    if (risultato.Ordine is not null)
    {
        var ordine = risultato.Ordine;
        return TypedResults.Created($"/ordini/{ordine.Id}", ordine);
    }

    if (risultato.ProdottoInesistente) return TypedResults.NotFound(risultato.Errore!);
    if (risultato.NonDisponibile) return TypedResults.Conflict(risultato.Errore!);
    return TypedResults.BadRequest(risultato.Errore!);
})
.WithName("CreateOrdine")
.WithSummary("Crea un nuovo ordine")
.WithDescription("Crea un ordine verificando varianti e disponibilita e decrementando le scorte.")
.Produces<OrdineResponse>(StatusCodes.Status201Created)
.Produces<string>(StatusCodes.Status400BadRequest)
.Produces<string>(StatusCodes.Status404NotFound)
.Produces<string>(StatusCodes.Status409Conflict);

ordini.MapGet("/", async Task<Ok<IReadOnlyList<OrdineResponse>>> (
    OrdineStore store, CancellationToken cancellationToken) =>
{
    var tutti = await store.GetTuttiAsync(cancellationToken);
    return TypedResults.Ok(tutti);
})
.WithName("GetOrdini")
.WithSummary("Elenca gli ordini")
.Produces<IReadOnlyList<OrdineResponse>>(StatusCodes.Status200OK);

ordini.MapGet("/{id:int}", async Task<Results<Ok<OrdineResponse>, NotFound>> (
    int id, OrdineStore store, CancellationToken cancellationToken) =>
{
    var ordine = await store.GetPerIdAsync(id, cancellationToken);
    return ordine is null
        ? TypedResults.NotFound()
        : TypedResults.Ok(ordine);
})
.WithName("GetOrdineById")
.WithSummary("Restituisce un ordine")
.Produces<OrdineResponse>(StatusCodes.Status200OK)
.Produces(StatusCodes.Status404NotFound);

app.Run();

// ---------------------------------------------------------------
// Funzioni di supporto (devono stare dopo app.Run();)
// ---------------------------------------------------------------
static bool TryGenere(string valore, out Genere genere) =>
    Enum.TryParse(valore, ignoreCase: true, out genere) && Enum.IsDefined(genere);

static bool TryReparto(string valore, out Reparto reparto) =>
    Enum.TryParse(valore, ignoreCase: true, out reparto) && Enum.IsDefined(reparto);

static string? Valida(ProdottoInput i)
{
    if (string.IsNullOrWhiteSpace(i.Nome)) return "Il nome è obbligatorio.";
    if (i.Prezzo <= 0) return "Il prezzo deve essere maggiore di zero.";
    if (string.IsNullOrWhiteSpace(i.Categoria)) return "La categoria è obbligatoria.";
    if (i.Disponibilita?.Any(d => d is null || d.Quantita < 0) == true)
        return "La disponibilita non puo avere quantita negative.";

    if (i.Disponibilita is not null)
    {
        var combinazioni = (i.Colori ?? new List<string>())
            .Where(c => !string.IsNullOrWhiteSpace(c))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .DefaultIfEmpty("")
            .SelectMany(colore => (i.Taglie ?? new List<string>())
                .Where(t => !string.IsNullOrWhiteSpace(t))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .DefaultIfEmpty("")
                .Select(taglia => (Colore: colore, Taglia: taglia)))
            .ToList();

        if (i.Disponibilita.Count != combinazioni.Count ||
            combinazioni.Any(c => i.Disponibilita.Count(d =>
                string.Equals(d.Colore, c.Colore, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(d.Taglia, c.Taglia, StringComparison.OrdinalIgnoreCase)) != 1))
        {
            return "Specifica una disponibilita per ogni combinazione di colore e taglia.";
        }
    }

    var slug = i.Categoria.Trim().ToLowerInvariant();
    if (!CatalogoMenu.Esiste(i.Genere, i.Reparto, slug))
    {
        var valide = string.Join(", ", CatalogoMenu.GetCategorie(i.Genere, i.Reparto).Select(c => c.Slug));
        return $"Categoria non valida per {i.Genere}/{i.Reparto}. Categorie ammesse: {valide}.";
    }

    return null;
}