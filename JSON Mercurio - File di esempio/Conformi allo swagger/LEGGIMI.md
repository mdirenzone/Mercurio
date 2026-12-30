# Esempi conformi allo swagger

Preparati da Codetex il 24/12/2026 partendo dagli esempi del tracciato Zamasport V2 (nella cartella superiore, invariati). Servono per sviluppare e provare il convertitore.

**Non sono file ricevuti dal cliente.** Tutti e sette superano il controllo con lo swagger Flowtique 1.1.1 e non contengono campi non previsti. Questo garantisce la forma, non che Flowtique li accetti: per saperlo servono il server di test e una bolla reale.

I numeri delle domande si riferiscono alla sezione 9.1 di `docs/analisi-integrazione-json.md`.

## Cosa è cambiato rispetto al tracciato

| File | Modifiche |
|---|---|
| Tutti | `companyCode` `01` |
| `ImportazioneBolla` | Aggiunto `resourceId`; classificazioni in minuscolo (`first_quality`); `productStockAddon` fuori da `product`; provincia, CAP e nazione con i valori di esempio dello swagger; tolti i campi non previsti `packages`, `unitsOfMeasure` e `skuAdditionalAttribute` |
| `Caricato` | Aggiunto `receivedOpenStockItems` vuoto; `parentResourceId` uguale al `resourceId` della bolla |
| `ControllatoContaParziale`, `ControllatoContaTotale` | `parentResourceId` uguale al `resourceId` della bolla; giudizio `T`, `S`, `R` al posto di `Z`; un restringimento e un accorciamento negativi |
| `Spedito` | `movementType` `transfer`; `quantityUom` su ogni riga; destinazione `WHSCDX` / `MGCDXCDXCHK` |
| `FatturatoDocItem`, `FatturatoDistinta` | `workflowCode` `INV01`; `invoiceReason` `service_invoice`; `businessPartnerCode` corretto e valorizzato con `10000933`; regole `doc` e `doc_item`, driver `doc` e `item` |

`priority` resta 3: il valore 10 indicato dal cliente non è ammesso (domanda 20).

## Dati della bolla mancanti

Questi dati erano in `skuAdditionalAttribute`, che lo swagger non prevede. Non sono stati spostati altrove, perché la posizione va indicata dal cliente (domanda 1):

- ordine (**obbligatorio** per Codetex) e stagione;
- bonifico concesso, peso lineare, peso pezza, peso GM2 e altezza.

La riga ordine non è un dato a sé: è unita all'ordine (domanda 2, chiusa). Senza l'ordine la bolla di questo esempio resta incompleta: serve anche a provare che il convertitore la fermi.

## Valori provvisori

| Valore | File | Da confermare |
|---|---|---|
| `workflowStatus` `READY_FOR_CONSUMER` | Bolla | Domanda 7 |
| `resourceId` `123` | Bolla | Valore inventato; formato da chiarire (domanda 10) |
| `parentResourceId` `123` | Caricato, conte | Il tracciato usa invece il numero bolla (domanda 11) |
| Assenza di `bonificoConcesso` e `cimossa` | Conte | Domanda 14 |
| `doc` = codice distinta, `item` = codice pezza | Fatture | Domanda 18, call sulle fatture |
| `referenceDocuments` | Fatture | Domanda 19, call sulle fatture |
| Unità di misura `MT` | Bolla, spedito, fatture | Domanda 21 |
| `serviceCode` `CODE01`, `CODE02`, `CODE03` | Fatture | Elenco dei servizi che Codetex deve inviare al cliente |

Nello Spedito destinazione, codice pezza e causale non sono più da confermare: i valori arrivano dalla vista e dalla procedura Oracle (domande 15, 16 e 17, chiuse il 30/12/2026). Chiusa anche la domanda 12: lo swagger ammette `receivedOpenStockItems` vuoto.
