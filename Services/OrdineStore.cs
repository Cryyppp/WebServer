using System.Text.Json;
using System.Text.Json.Serialization;
using NegozioVestiti.Models;

namespace NegozioVestiti.Services;

public sealed class OrdineStore
{
    private readonly string _percorso;
    private readonly ProdottoStore _prodotti;
    private readonly object _lock = new();
    private List<Ordine> _ordini = new();

    private static readonly JsonSerializerOptions _opzioni = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public OrdineStore(IWebHostEnvironment env, ProdottoStore prodotti)
    {
        var cartella = Path.Combine(env.ContentRootPath, "Data");
        Directory.CreateDirectory(cartella);
        _percorso = Path.Combine(cartella, "ordini.json");
        _prodotti = prodotti;
        Carica();
    }

    public Task<IReadOnlyList<OrdineResponse>> GetTuttiAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_lock)
        {
            IReadOnlyList<OrdineResponse> ordini = _ordini
                .OrderByDescending(o => o.Id)
                .Select(ToResponse)
                .ToList();
            return Task.FromResult(ordini);
        }
    }

    public Task<OrdineResponse?> GetPerIdAsync(int id, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_lock)
        {
            var ordine = _ordini.FirstOrDefault(o => o.Id == id);
            return Task.FromResult(ordine is null ? null : ToResponse(ordine));
        }
    }

    public Task<(OrdineResponse? Ordine, string? Errore, bool ProdottoInesistente, bool NonDisponibile)> CreaAsync(
        OrdineInput input,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(input.NomeCliente))
            return Task.FromResult<(OrdineResponse?, string?, bool, bool)>((null, "Il nome del cliente e obbligatorio.", false, false));
        if (string.IsNullOrWhiteSpace(input.Email))
            return Task.FromResult<(OrdineResponse?, string?, bool, bool)>((null, "L'e-mail del cliente e obbligatoria.", false, false));
        if (input.Righe is null || input.Righe.Count == 0)
            return Task.FromResult<(OrdineResponse?, string?, bool, bool)>((null, "L'ordine deve contenere almeno una riga.", false, false));

        lock (_lock)
        {
            var prenotazione = _prodotti.RiservaDisponibilita(input.Righe, cancellationToken);
            if (prenotazione.Righe is null)
            {
                return Task.FromResult<(OrdineResponse?, string?, bool, bool)>((
                    null,
                    prenotazione.Errore,
                    prenotazione.ProdottoInesistente,
                    prenotazione.NonDisponibile));
            }

            var righe = prenotazione.Righe.Select(r => new RigaOrdine
            {
                ProdottoId = r.ProdottoId,
                Sku = r.Sku,
                Nome = r.Nome,
                Colore = r.Colore,
                Taglia = r.Taglia,
                Quantita = r.Quantita,
                PrezzoUnitario = r.PrezzoUnitario
            }).ToList();

            var id = _ordini.Count == 0 ? 1 : _ordini.Max(o => o.Id) + 1;
            var ordine = new Ordine
            {
                Id = id,
                CreatoIl = DateTimeOffset.UtcNow,
                NomeCliente = input.NomeCliente.Trim(),
                Email = input.Email.Trim(),
                Righe = righe,
                Stato = "Confermato",
                Note = string.IsNullOrWhiteSpace(input.Note) ? null : input.Note.Trim()
            };

            _ordini.Add(ordine);
            try
            {
                Salva();
            }
            catch
            {
                _ordini.Remove(ordine);
                _prodotti.RipristinaDisponibilita(prenotazione.Righe);
                throw;
            }

            return Task.FromResult<(OrdineResponse?, string?, bool, bool)>((ToResponse(ordine), null, false, false));
        }
    }

    private static OrdineResponse ToResponse(Ordine ordine)
    {
        var righe = ordine.Righe.Select(r =>
            new RigaOrdineResponse(
                r.ProdottoId,
                r.Sku,
                r.Nome,
                r.Colore,
                r.Taglia,
                r.Quantita,
                r.PrezzoUnitario,
                r.PrezzoUnitario * r.Quantita)).ToList();

        return new OrdineResponse(
            ordine.Id,
            ordine.CreatoIl,
            ordine.NomeCliente,
            ordine.Email,
            righe,
            righe.Sum(r => r.Subtotale),
            ordine.Stato,
            ordine.Note);
    }

    private void Carica()
    {
        if (File.Exists(_percorso))
        {
            var json = File.ReadAllText(_percorso);
            _ordini = JsonSerializer.Deserialize<List<Ordine>>(json, _opzioni) ?? new();
            return;
        }

        _ordini = new();
    }

    private void Salva()
    {
        var json = JsonSerializer.Serialize(_ordini, _opzioni);
        var temp = _percorso + ".tmp";
        File.WriteAllText(temp, json);
        File.Move(temp, _percorso, overwrite: true);
    }

    private sealed class Ordine
    {
        public int Id { get; set; }
        public DateTimeOffset CreatoIl { get; set; }
        public string NomeCliente { get; set; } = "";
        public string Email { get; set; } = "";
        public List<RigaOrdine> Righe { get; set; } = new();
        public string Stato { get; set; } = "Confermato";
        public string? Note { get; set; }
    }

    private sealed class RigaOrdine
    {
        public int ProdottoId { get; set; }
        public string Sku { get; set; } = "";
        public string Nome { get; set; } = "";
        public string? Colore { get; set; }
        public string? Taglia { get; set; }
        public int Quantita { get; set; }
        public decimal PrezzoUnitario { get; set; }
    }
}
