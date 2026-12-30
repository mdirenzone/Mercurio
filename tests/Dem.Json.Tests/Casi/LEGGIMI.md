# Casi di prova del motore JSON

Ogni cartella contiene un profilo (`profilo.json`), un documento (`documento.json`) e il CSV atteso (`atteso.csv`), scritto a mano e non generato dal motore. Per aggiungere un formato basta una nuova cartella: i test la trovano da soli.

| Cartella | Cosa prova |
|---|---|
| `bolla-tracciato-v2` | Bolla secondo il tracciato Zamasport V2: attributi codice/valore, collegamento con il catalogo, magazzino scelto in base alla classificazione |
| `ordini-annidati` | Elenco alla radice, tre livelli di righe, numeri e date in formato italiano |
| `json-da-xml` | Oggetto singolo al posto dell'elenco, nomi con `@`, `#`, punto e barra, numeri scritti come testo |
| `attributi-nel-catalogo` | Attributo dentro un elemento collegato, codifica Windows-1252, virgolette |
| `solo-testata` | Documento senza righe, valori tradotti, testo su più righe |

**`bolla-tracciato-v2` non è il profilo definitivo.** Il documento parte dall'esempio dell'Excel, con due righe e valori modificati per la prova:

- l'ordine è quello dell'esempio (`S01-E01-2026-1`). La riga ordine è unita all'ordine in `BAU_MATORDINE`, ma resta da capire se il valore del cliente la contiene già;
- gli `skuCode` hanno 10 caratteri come nel tracciato, mentre negli esempi del cliente ne hanno 13;
- `skuAdditionalAttribute` non è previsto dallo swagger;
- la pezza fornitore resta vuota: in quel caso la procedura Oracle usa la pezza cliente;
- separatore, codifica e formato dei numeri del CSV sono provvisori, in attesa delle prove sui servizi DEM.

Gli altri quattro casi sono inventati e non riguardano clienti reali.
