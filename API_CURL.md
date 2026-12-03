# Comandi API con curl

Avvia il server con `dotnet run`. Gli esempi usano `http://localhost:5294`.
Le enum `genere` e `reparto` accettano valori come `uomo`, `donna`,
`abbigliamento`, `calzature` e `accessori`.
I prodotti includono `disponibilita`, con una quantità per ogni combinazione
di colore e taglia. Le combinazioni già presenti vengono inizializzate a 10
unità; le quantità vengono decrementate quando un ordine viene confermato.

## Server e documentazione

```bash
curl -X GET "http://localhost:5294/"
```

Risultato atteso: messaggio `Server della maison attivo!`.

```bash
curl -X GET "http://localhost:5294/openapi/v1.json"
```

Risultato atteso: documento OpenAPI in JSON. Disponibile quando il server gira
in ambiente Development.

## Catalogo

### Menu di un genere

```bash
curl -X GET "http://localhost:5294/catalogo/uomo"
```

Risultato atteso: elenco dei reparti con categorie e numero di prodotti per
genere Uomo.

```bash
curl -X GET "http://localhost:5294/catalogo/donna"
```

Risultato atteso: elenco dei reparti con categorie e numero di prodotti per
genere Donna.

### Prodotti di un reparto

```bash
curl -X GET "http://localhost:5294/catalogo/uomo/abbigliamento"
```

Risultato atteso: prodotti del reparto indicato. Sono disponibili i filtri
opzionali `collezione`, `colore`, `taglia`, `prezzoMin`, `prezzoMax`, `nuovi`
e `ordina`.

```bash
curl -X GET "http://localhost:5294/catalogo/uomo/abbigliamento?collezione=Cashmere&prezzoMin=100&prezzoMax=3000&ordina=prezzo-desc"
```

Risultato atteso: prodotti Uomo di Abbigliamento della collezione Cashmere,
nella fascia di prezzo richiesta, ordinati dal più caro. Valori `ordina`
supportati: `prezzo-asc`, `prezzo-desc`, `nome`, `novita`.

### Prodotti di una categoria

```bash
curl -X GET "http://localhost:5294/catalogo/uomo/abbigliamento/giacche-e-blazer"
```

Risultato atteso: prodotti della categoria specificata; se la categoria non
esiste per genere e reparto, la risposta è `404 Not Found`.

## Collezioni e nuovi arrivi

```bash
curl -X GET "http://localhost:5294/collezioni"
```

Risultato atteso: elenco delle collezioni presenti nel catalogo.

```bash
curl -X GET "http://localhost:5294/collezioni?genere=donna"
```

Risultato atteso: collezioni dei prodotti da donna.

```bash
curl -X GET "http://localhost:5294/nuovi-arrivi"
```

Risultato atteso: elenco di tutti i nuovi arrivi.

```bash
curl -X GET "http://localhost:5294/nuovi-arrivi?genere=uomo"
```

Risultato atteso: nuovi arrivi da uomo.

## Prodotti

### Elenco e ricerca per ID

```bash
curl -X GET "http://localhost:5294/prodotti/"
```

Risultato atteso: elenco dei prodotti. Si possono applicare i filtri
`collezione`, `colore`, `taglia`, `prezzoMin`, `prezzoMax`, `nuovi` e `ordina`.

```bash
curl -X GET "http://localhost:5294/prodotti/?colore=blu&taglia=50&ordina=prezzo-asc"
```

Risultato atteso: prodotti blu disponibili in taglia 50, ordinati dal meno caro.

```bash
curl -X GET "http://localhost:5294/prodotti/1"
```

Risultato atteso: dettagli del prodotto con ID `1`; se non esiste, la risposta
è `404 Not Found`.

### Creazione

```bash
curl -X POST "http://localhost:5294/prodotti/" \
  -H "Content-Type: application/json" \
  -d '{
    "nome": "Giacca di prova",
    "descrizione": "Giacca in lana",
    "genere": "Uomo",
    "reparto": "Abbigliamento",
    "categoria": "giacche-e-blazer",
    "collezione": "Lana",
    "materiale": "100% lana",
    "prezzo": 500,
    "colori": ["blu"],
    "taglie": ["48", "50"],
    "disponibilita": [
      { "colore": "blu", "taglia": "48", "quantita": 10 },
      { "colore": "blu", "taglia": "50", "quantita": 10 }
    ],
    "nuovoArrivo": false
  }'
```

Risultato atteso: `201 Created` con i dati del prodotto creato, incluso l'ID
assegnato dal server e la disponibilità per taglia e colore. Se omesso, il
campo `disponibilita` viene inizializzato a 10 per ciascuna combinazione.

### Aggiornamento completo

```bash
curl -X PUT "http://localhost:5294/prodotti/17" \
  -H "Content-Type: application/json" \
  -d '{
    "nome": "Giacca in lana aggiornata",
    "descrizione": "Giacca leggera in lana aggiornata",
    "genere": "Uomo",
    "reparto": "Abbigliamento",
    "categoria": "giacche-e-blazer",
    "collezione": "Lana",
    "materiale": "100% lana",
    "prezzo": 990,
    "colori": ["blu"],
    "taglie": ["48", "50", "52"],
    "disponibilita": [
      { "colore": "blu", "taglia": "48", "quantita": 10 },
      { "colore": "blu", "taglia": "50", "quantita": 10 },
      { "colore": "blu", "taglia": "52", "quantita": 10 }
    ],
    "nuovoArrivo": true
  }'
```

Risultato atteso: `200 OK` con il prodotto aggiornato. Se i dati non sono
validi, la risposta è `400 Bad Request`; se l'ID non esiste, `404 Not Found`.
Includi tutte le combinazioni nel campo `disponibilita`; se il campo viene
omesso, le quantità delle combinazioni già presenti vengono mantenute.

### Eliminazione

```bash
curl -X DELETE "http://localhost:5294/prodotti/16" -i
```

Risultato atteso: `204 No Content` se il prodotto è stato eliminato;
`404 Not Found` se l'ID non esiste.

**Attenzione:** PUT modifica i dati del prodotto e DELETE lo rimuove
definitivamente dal catalogo salvato. Cambia l'ID dell'esempio se necessario.

## Ordini

### Come effettuare un ordine

1. Cerca il prodotto nel catalogo e annota il suo ID.
2. Controlla le quantità disponibili per colore e taglia:

```bash
curl -X GET "http://localhost:5294/prodotti/17"
```

Nel campo `disponibilita` trovi le varianti e le rispettive quantità. Per
esempio, scegli `colore: "blu"` e `taglia: "48"` solo se la quantità disponibile
è sufficiente per l'ordine. Se il prodotto ha più colori o taglie, specifica
entrambi nella riga dell'ordine.

3. Invia l'ordine con `POST /ordini/`. Sostituisci i dati cliente, l'ID del
prodotto, colore, taglia e quantità con quelli desiderati:

```bash
curl -X POST "http://localhost:5294/ordini/" \
  -H "Content-Type: application/json" \
  -d '{
    "nomeCliente": "Mario Rossi",
    "email": "mario.rossi@example.com",
    "note": "Consegna in negozio",
    "righe": [
      {
        "prodottoId": 17,
        "quantita": 1,
        "colore": "blu",
        "taglia": "48"
      }
    ]
  }'
```

Risultato atteso: `201 Created` con riepilogo dell'ordine, ID assegnato, righe
e totale. Le scorte vengono scalate automaticamente. Se una riga non è valida,
la risposta è `400 Bad Request`; se il prodotto indicato non esiste, la risposta
è `404 Not Found`. Se la variante è esaurita o la quantità richiesta supera la
disponibilità, la risposta è `409 Conflict`; per un prodotto esaurito il
messaggio è `attualmente non disponibile`.

### Elenco e ricerca per ID

```bash
curl -X GET "http://localhost:5294/ordini/"
```

Risultato atteso: elenco degli ordini salvati.

```bash
curl -X GET "http://localhost:5294/ordini/1"
```

Risultato atteso: dettagli dell'ordine con ID `1`; se non esiste, la risposta
è `404 Not Found`.
