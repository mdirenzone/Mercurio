# Casi di prova del motore in uscita

Ogni cartella contiene un profilo (`profilo.json`), uno o più CSV scritti a mano e un file `casi.json` che indica, per ogni CSV, il JSON atteso. `casi.json` può contenere anche il contratto da rispettare e i riferimenti già conservati dal documento di origine. Per aggiungere un formato basta una nuova cartella.

| Cartella | Cosa prova |
|---|---|
| `caricato` | Valori fissi, elenco vuoto, riferimento alla bolla |
| `conta` | Un solo profilo per conta parziale e totale: pezze raggruppate, somma dei metri, attributi codice/valore, numeri negativi |
| `spedito` | Numero di riga progressivo, unità di misura fissa, destinazione letta dal CSV |
| `fatturato` | Un solo profilo per `doc` e `doc_item`: il driver senza valore non viene scritto |
| `fatturato-per-driver` | Le stesse righe con un driver per riga, come suggeriscono le colonne `DRIVER_CODE` e `driverValue` del tracciato, più una riga in economia senza attribuzione |
| `ordini-colli-articoli` | Elenco alla radice, tre livelli, somme a ogni livello, righe dello stesso ordine non vicine, CSV senza intestazione |
| `esito-con-avvisi` | Valori vuoti scritti come testo vuoto o `null`, dettaglio facoltativo |

**I primi cinque non sono profili definitivi.** Usano le colonne del tracciato Zamasport V2 e devono ridare gli esempi in `JSON Mercurio - File di esempio/Conformi allo swagger`, che contengono valori provvisori (`fatturato-per-driver` parte dallo stesso esempio, senza `referenceDocuments` e con una riga in più). In più:

- i CSV sono scritti a mano: non sono stati prodotti dai package né da `TX_CORE`;
- separatore, date e decimali sono ipotesi, in attesa delle prove sui servizi DEM;
- alcune colonne del fatturato (`TIPO_DOC`, `NUMERO_DOC`, `DATA_DOC`, `REGOLA`, `CODICE_DISTINTA`) hanno nomi inventati, perché il tracciato è ancora in corso;
- le colonne `MAGAZZINO_DEST` e `UBICAZIONE_DEST` dello spedito hanno nomi inventati: la destinazione arriva dalla vista Oracle, ma il nome delle colonne non è ancora noto;
- `DIS_SALDO` usa `S` e `N`, valori ipotizzati: il tracciato dice solo "a saldo o no";
- gli attributi della conta hanno il tipo degli esempi JSON, che è quello corretto, anche se il tracciato li indica tutti come testo;
- il numero di riga della bolla arriva dai riferimenti conservati. Se lo fornirà la procedura Oracle, basterà leggerlo da una colonna;
- azienda, priorità e altri valori fissi stanno nel profilo. Il tracciato li elenca anche tra i campi Codetex: se il package li scrive nel CSV, quelle colonne vengono ignorate;
- `BEM` contiene una chiave diversa per ogni messaggio, come confermato il 30/12/2026: la fornisce la procedura Oracle.

Gli ultimi due casi sono inventati e non riguardano clienti reali.
