namespace NegozioVestiti.Models;

public enum Genere
{
    Uomo,
    Donna
}

public enum Reparto
{
    Abbigliamento,
    Calzature,
    Accessori
}

public class Prodotto
{
    public int Id { get; set; }
    public string Sku { get; set; } = "";            // codice articolo, es. UOM-00001
    public string Nome { get; set; } = "";
    public string Descrizione { get; set; } = "";
    public Genere Genere { get; set; }
    public Reparto Reparto { get; set; }
    public string Categoria { get; set; } = "";      // slug, es. "giacche-e-blazer"
    public string Collezione { get; set; } = "";     // es. "Cashmere", "Lino"
    public string Materiale { get; set; } = "";      // es. "100% cashmere"
    public decimal Prezzo { get; set; }
    public List<string> Colori { get; set; } = new();
    public List<string> Taglie { get; set; } = new();
    public List<DisponibilitaVariante> Disponibilita { get; set; } = new();
    public bool NuovoArrivo { get; set; }
}

/// <summary>Quantità disponibile per una combinazione di colore e taglia.</summary>
public sealed record DisponibilitaVariante(string Colore, string Taglia, int Quantita);

// Dati che il client invia in POST/PUT (Id e Sku li decide il server)
public record ProdottoInput(
    string Nome,
    string? Descrizione,
    Genere Genere,
    Reparto Reparto,
    string Categoria,
    string? Collezione,
    string? Materiale,
    decimal Prezzo,
    List<string>? Colori,
    List<string>? Taglie,
    bool NuovoArrivo,
    List<DisponibilitaVariante>? Disponibilita = null);

// Filtri opzionali che il client può passare nell'URL (?collezione=Cashmere&ordina=prezzo-desc ...)
public record FiltroProdotti(
    string? Collezione,
    string? Colore,
    string? Taglia,
    decimal? PrezzoMin,
    decimal? PrezzoMax,
    bool? Nuovi,
    string? Ordina);

// Risposta del "menu" di navigazione del catalogo
public record CategoriaMenu(string Slug, string Nome, int Prodotti);
public record RepartoMenu(string Reparto, int Prodotti, List<CategoriaMenu> Categorie);

/// <summary>Riga richiesta per creare un ordine.</summary>
public sealed record RigaOrdineInput
{
    public required int ProdottoId { get; init; }
    public required int Quantita { get; init; }
    public string? Colore { get; init; }
    public string? Taglia { get; init; }
}

/// <summary>Payload inviato dal client per creare un ordine.</summary>
public sealed record OrdineInput
{
    public required string NomeCliente { get; init; }
    public required string Email { get; init; }
    public required List<RigaOrdineInput> Righe { get; init; }
    public string? Note { get; init; }
}

/// <summary>Riga di un ordine restituita dalle API.</summary>
public sealed record RigaOrdineResponse(
    int ProdottoId,
    string Sku,
    string Nome,
    string? Colore,
    string? Taglia,
    int Quantita,
    decimal PrezzoUnitario,
    decimal Subtotale);

/// <summary>Ordine restituito dalle API.</summary>
public sealed record OrdineResponse(
    int Id,
    DateTimeOffset CreatoIl,
    string NomeCliente,
    string Email,
    IReadOnlyList<RigaOrdineResponse> Righe,
    decimal Totale,
    string Stato,
    string? Note);