# Analisi di fattibilità: integrazione del formato JSON

Data: 23/12/2026, aggiornata il 24/12/2026 con lo swagger, la mail del cliente e il tracciato Excel completo, e il 29/12/2026 con i due database separati, la ripartizione interna delle attività e il nuovo ordine di sviluppo. Solo analisi: per l'integrazione JSON non è stato ancora scritto codice e il database non è stato interrogato.

Fonti: codice di questo repository, gli altri documenti in `docs/`, compresa la guida al monitoraggio del 28/12/2026, il tracciato Zamasport V2 (Excel completo, salvato il 24/12/2026), i sette file in `JSON Mercurio - File di esempio/`, lo swagger `Flowtique_StockmoverAPI_Codetex_V1.json` (versione 1.1.1) con i valori comunicati via mail, documentazione Microsoft e Oracle.

---

## 1. Conclusione

L'integrazione è fattibile. La soluzione consigliata ha tre parti:

1. **Un profilo JSON collegato allo schema.** Dice da quale punto del JSON si legge ogni campo. L'operatore lo crea con una procedura guidata: carica un file di esempio, il programma propone gli abbinamenti, lui conferma guardando valori reali. Non vede mai la sintassi JSON.
2. **Un convertitore**, cioè un nuovo servizio Windows separato dalla console. In entrata preleva i JSON dal cliente e produce il CSV che i servizi DEM sanno già elaborare. In uscita fa il percorso inverso. Il collegamento con il cliente è intercambiabile: API, SFTP o cartella di rete.
3. **Nessuna modifica** ai servizi esistenti (`RX_GATEWAY`, `RX_CORE`, `TX_CORE`, `TX_SENDER`), alle tabelle che leggono e ai package Oracle in entrata per effetto del JSON. Le modifiche gestionali già previste, come lo spacchettamento delle bolle da fornitore, seguono un percorso proprio (sezione 3.6). In uscita un messaggio nuovo può richiedere un package che estragga i dati (sezione 4.1); per Zamasport quelli necessari risultano pronti, tranne la fatturazione.

Il motivo principale è che chi elabora davvero i file è `RX_CORE`, il cui sorgente non è in questo repository. Aggiungere "JSON" solo in Schemi e Flussi permetterebbe di configurarlo, ma nessuno lo elaborerebbe.

**Correzione del 29/12/2026: i cataloghi sono due.** La versione precedente dava per scontato che Mercurio, console online e servizi DEM usassero lo stesso catalogo. La guida al monitoraggio riporta invece come verificato che la console online usa SQL Server e Mercurio usa Oracle. La soluzione resta valida, ma il flusso CSV va configurato anche nella console online e il profilo deve contenere il formato esatto del CSV (sezione 6.3).

**Cosa cambia con lo swagger.** Zamasport non usa una cartella condivisa: è Codetex a chiamare le API di Flowtique, sia per prelevare le bolle sia per inviare conte, spedizioni e fatture. Profilo e convertitore restano validi; cambia il modo in cui il convertitore scambia i file (sezioni 6.1 e 6.2).

**Cosa aggiunge il tracciato completo.** La prima analisi disponeva solo del foglio della bolla. L'Excel contiene anche Caricato, Controllato, Spedito e Fatturato, con le colonne Codetex già abbinate ai campi JSON. Conferma l'impianto, ma evidenzia alcune correzioni da fare prima di inviare le conte: le principali sono la chiave del documento e il numero di riga (sezione 3.5).

**Swagger, mail e tracciato non sono ancora sufficienti** per completare l'integrazione con Zamasport: mancano dati della bolla, regole di conferma e accessi (sezioni 3.3, 3.4, 3.5 e 9).

**Prima di completare il profilo Zamasport e avviare il flusso serve chiudere quattro punti** (il sorgente dei servizi DEM non è indispensabile, vedi sezione 4.1):

| Punto | Perché blocca |
|---|---|
| I dati della bolla assenti dallo swagger, con una bolla reale aggiornata | 7 campi del tracciato, tra cui l'ordine obbligatorio, non hanno più una sorgente; manca anche la riga ordine (sezione 3.3) |
| Conferma di presa in carico, indirizzo del server e credenziali | Senza, non si possono prelevare le bolle in modo sicuro né provare il collegamento |
| Le prove sui servizi DEM della sezione 4.1 | Confermano come `RX_CORE` legge i file e `TX_CORE` li scrive |
| Il flusso CSV presente e attivo nella console online | I servizi DEM non vedono ciò che è configurato solo in Mercurio (sezione 6.3) |

I primi tre dipendono dal cliente o da prove sui servizi, il quarto è interno. Il motore di conversione, i profili, la procedura guidata e il convertitore non dipendono da questi punti e possono partire prima (sezione 8).

---

## 2. Come funziona oggi il progetto

```
Schema (campi del file) -> Flusso (canale, maschera file, package) -> Output (colonne DB)
         |                          |
         +-- catalogo della console online (SQL Server, TB_*) --+
                                    |
      RX_GATEWAY scarica -> RX_CORE legge il file -> TB_RX_COMMON -> package EASY_DEM
```

Cosa conta per il JSON:

- **I formati sono piatti.** Ogni riga del file è una riga di dati. Un JSON è invece ad albero.
- **Mercurio non è il catalogo dei servizi.** Le sue tabelle `MRC_*` sono su Oracle e derivano da una copia di quelle online; da allora i due cataloghi sono cambiati separatamente. Uno schema o un flusso salvato in Mercurio non arriva ai servizi.
- **L'elenco formati di Mercurio arriva dal suo database** (`MRC_FORMATIDOCUMENTO`). Il codice conosce gli id da 1 a 6. XML (5) è dichiarato in [CatalogRules.cs:15](../src/Dem.Anagrafiche/Catalog/CatalogRules.cs) ma non è usato altrove: non prova che i servizi sappiano leggere file ad albero.
- **"Importa da file di esempio" esiste già** in [schemas-screen.tsx:507](../src/dem-web/components/catalogo/schemas-screen.tsx), con gli endpoint `/api/schemas/preview` e `/propose`. È il punto naturale in cui inserire il JSON.
- **Oggi un JSON non sarebbe gestito:** l'anteprima lo taglierebbe a ogni `;`, l'elenco campi risponderebbe che serve un file di configurazione.
- **Il collegamento schema → output avviene per nome identico** del campo. Se il campo si chiama `BAU_MATORDINE` in entrambi, si collega da solo. Il profilo JSON può sfruttarlo.
- **I servizi hanno già il polling** su FTP, SFTP, cartella di rete e mail, ma dopo il download il file passa a `RX_CORE`.

---

## 3. Cosa emerge da esempi, swagger, mail e tracciato

Ho provato la mappatura con uno script temporaneo, fuori dal progetto, applicando le indicazioni del tracciato. Questi risultati riguardano i file di esempio, precedenti allo swagger.

| File provato | Campi risolti |
|---|---|
| Payload contenuto nel tracciato CSV | **18 su 21** |
| `ImportazioneBolla.json` | **1 su 21** |

I 3 campi non risolti del primo caso (`PEZZA FORNITORE`, `NOTE`, `Riga_Ordine`) non hanno una sorgente JSON nel tracciato.

### 3.1 Problemi da chiarire con Zamasport

La colonna "Situazione al 24/12/2026" tiene conto di swagger, mail e tracciato completo.

| # | Problema | Effetto | Situazione al 24/12/2026 |
|---|---|---|---|
| 1 | In `ImportazioneBolla.json` i blocchi `referenceDocuments`, `putawayRules`, `skuDetails` e `skuCatalog` sono dentro `item > sender`. Nel tracciato sono dentro `item` | Uno schema costruito su quel file non leggerebbe i file reali | **Risolto:** lo swagger li prevede dentro `item`, come il tracciato. L'esempio è errato |
| 2 | `Riga_Ordine` è obbligatorio ma non ha sorgente JSON | Bolla incompleta: serve il campo, oppure un valore predefinito concordato | **Aperto:** assente anche nello swagger. Nel tracciato non ha nemmeno un campo Codetex abbinato |
| 3 | `PEZZA CLIENTE` prevede 10 caratteri, l'esempio `X000000000001` ne ha 13 | Troncamento o scarto | **Aperto:** anche l'esempio di `skuCode` nello swagger ha 13 caratteri e non c'è un limite. Nel tracciato la lunghezza è ancora 10: il campo va allargato |
| 4 | `PEZZA FORNITORE`: "se nullo = pezza cliente" | Serve una regola di riserva | **Aperto:** nessun campo dedicato. Il tracciato si contraddice: il nome del campo dice "= pezza cliente", la nota dice "verrà inserito un progressivo". Va scelta una sola regola |
| 5 | Articolo e colore, fornitore e cliente, puntano allo stesso dato (`style`, `color`) | Tecnicamente possibile; da confermare che sia voluto | **Aperto** |
| 6 | Le note `0,01` e `INT` sui campi numerici non dicono se indicano i decimali o un divisore | Rischio di quantità sbagliate di 100 volte | **Aperto:** lo swagger indica solo "number" |
| 7 | `Plant` e `Location` non hanno posizione né lunghezza | Da completare nel tracciato | **Aperto** (interno). I campi Codetex sono `BAU_MATTESTO1` e `BAU_MATTESTO2`. I codici `WHSCDX` e `MGCDXCDXCHK` della mail non riguardano la bolla: il tracciato li usa nello Spedito (sezione 3.4) |
| 8 | Nelle fatture la chiave è `businessPartnetCode` (refuso) | Se è così anche nei file reali va scritta uguale | **Risolto:** la chiave corretta è `businessPartnerCode` |

### 3.2 Le strutture che il motore deve saper leggere

Dai sette file emergono sei casi. Sono generali: coprono la maggior parte dei JSON gestionali, non solo questi.

| Caso | Esempio | Come lo vede l'operatore |
|---|---|---|
| Valore semplice | `sourceResourceKey` | "Numero bolla: S01-M01-2026-01-1" |
| Elenco che genera righe | `skuDetails` | "Una riga per ogni articolo" |
| Elenco dentro un elenco | conta: articolo → pezze | "Una riga per ogni pezza", con i dati dell'articolo ripetuti |
| Elenco di attributi codice/valore | `attributeCode: "pesoLineare"`, `numberValue: 5` | Un dato normale chiamato "pesoLineare" |
| Collegamento tra due elenchi | `skuDetails` e `skuCatalog` tramite `skuCode` | "Dati collegati per codice articolo" |
| Scelta condizionata | la destinazione con classificazione uguale a quella della riga | "Prendi la destinazione dove classificazione = classificazione della riga" |

La prova ha riconosciuto da sola elenchi, attributi codice/valore e collegamento su `skuCode`. Ha però anche scambiato le righe di `Spedito.json` per un elenco di attributi. **Quindi il programma può proporre, ma l'operatore deve confermare.** Con una sola riga di esempio i dati sono ambigui: conviene caricare 2-3 file, di cui almeno uno con più righe.

### 3.3 Confronto con lo swagger

**I sette file di esempio sono superati.** Validati contro lo swagger, solo le due conte sono conformi:

| File | Esito | Differenze |
|---|---|---|
| `ImportazioneBolla` | Non conforme | Blocchi nel punto sbagliato, attributi di riga non previsti, codici in maiuscolo (`FIRST_QUALITY` invece di `first_quality`), `productStockAddon` spostato fuori da `product` |
| `Caricato` | Non conforme | Manca `receivedOpenStockItems`, obbligatorio. Un elenco vuoto è formalmente valido |
| `ControllatoContaParziale`, `ControllatoContaTotale` | **Conformi** | Da confermare i codici degli attributi (nuance, distinta, giudizio…), che lo swagger non elenca |
| `Spedito` | Non conforme | `movementType` non ammesso, manca `quantityUom` sulle righe |
| `FatturatoDistinta`, `FatturatoDocItem` | Non conformi | Refuso su `businessPartnerCode`; regole e driver con valori non ammessi (`DOC`, `DISTINTA`) |

**Per la bolla lo swagger copre 11 campi su 21, contro i 18 dell'esempio.** Le righe (`skuDetails`) non prevedono più `skuAdditionalAttribute`, da cui il tracciato ricava sette campi:

| Campo senza sorgente | Obbligatorio | Possibile sorgente nello swagger, da far confermare |
|---|---|---|
| Ordine | **Sì** | `operationalSupplyReference` sulla riga, oppure `stockSupplyReference` |
| Stagione | No | `productStockAddon.season` |
| Peso pezza dichiarato | No | `product.physicalMeasurements.grossWeight` |
| Bonifico, peso lineare, peso GM2, altezza | No | `product.additionalAttributes` |

Il tracciato aggiornato continua a prevedere questi sette campi in `skuAdditionalAttribute`, quindi non è allineato allo swagger. Per peso lineare e peso GM2 indica però cosa fare se mancano: scrivere 0, perché i valori vengono inseriti dopo in Codetex. La loro assenza non è quindi bloccante.

Lo swagger non vieta campi aggiuntivi: è possibile che gli attributi arrivino comunque e che manchino solo nella documentazione. **Non vanno abbinati per ipotesi:** serve la risposta del cliente.

Altri punti rilevati:

- **Quasi tutti i campi della bolla sono facoltativi**, compresi `skuCode` e `quantity`. Il controllo degli obbligatori resta quindi a carico del profilo.
- **Lo stato da filtrare è incerto:** `READY_FOR_CONSUMER` nell'esempio, `READY_TO_RECEIVE` nello swagger.
- **`resourceId`** deve essere solo numerico secondo la regola formale, ma gli esempi riportano `r_123`.
- **Non esistono chiamate** per confermare una bolla prelevata, né per modificare o annullare un documento inviato.
- **La risposta del login non è descritta:** nome del token, durata e rinnovo sono ignoti.

### 3.4 Valori comunicati via mail

| Dato | Valore | Esito |
|---|---|---|
| `companyCode` | `01` | Utilizzabile. È un testo: lo zero iniziale va mantenuto |
| `workflowCode` | `ASN01` bolla, `REC01` caricato/controllato, `MOV01` spedito, `INV01` fatturato | Utilizzabili. Per le fatture `INV01` sostituisce `INV001` degli esempi |
| `priority` | `10` | **Non valido:** lo swagger ammette da 1 a 4. Il campo è facoltativo. Il tracciato riporta ancora 10 in tutti i messaggi, come valore fittizio |
| `movementType` | `transfer` | Utilizzabile. Per la destinazione vedi la riga successiva |
| `plantCode`, `locationCode` | `WHSCDX`, `MGCDXCDXCHK` | **Da confermare:** la mail non dice se sono origine o destinazione. Il tracciato li usa come **destinazione** dello Spedito e prende l'origine da plant e location della bolla. I nomi fanno però pensare a un magazzino Codetex |
| `invoiceType`, `invoiceReason` | `service_invoice` | Utilizzabili |
| `assignmentRule` | `doc_item`, `doc` | Validi. Manca quando usare l'uno o l'altro; il tracciato segnala da definire anche le fatture in economia |
| `driverCode` | `doc`, `item` | Validi. Per il tracciato `doc` è il codice distinta e `item` l'IDCDX, cioè il codice pezza Codetex |
| `businessPartnerCode` | `10000933` | Utilizzabile |

Il `baseUrl` è atteso a inizio gennaio 2027. Il cliente aspetta da Codetex l'**elenco dei servizi fatturati**, da cui dipendono i `serviceCode` delle fatture.

### 3.5 Cosa aggiunge il tracciato completo

**Stato dei lavori lato Codetex**, come riportato nell'Excel e non verificato su Oracle:

| Messaggio | Cartella e file | Package | Stato |
|---|---|---|---|
| Bolla | `import_bolla`, `bolla_*.csv` | `ZAMASPORT.LOADER_BOLLA_2027` | Schema, flusso e package fatti. Prevista una modifica per le bolle da fornitore (sezione 3.6) |
| Caricato | `caricato`, `bem_[key].csv` | `ZAMASPORT.SP_TX_CARICATO_2027` | Schema e package fatti; nel flusso va sostituito lo schema |
| Controllato | `controllato`, `distinta_[key].csv` | `ZAMASPORT.SP_TX_CONTROLLATO_2027` | Come sopra |
| Spedito | `spedito`, `ddt_[key].csv` | `ZAMASPORT.SP_TX_SPEDITO_2027` | Come sopra |
| Fatturato | `fatturato`, `fattura_[key].csv` | `ZAMASPORT.SP_TX_FATTURATO` | Schema e flusso fatti; package in corso (Walter), in attesa di una vista |

Le cartelle sono in `\\172.22.1.1\Easycheck\Package\Personalizzazioni\Zamasport\`. Sono già cartelle interne con un CSV per documento: è lo schema previsto per il convertitore. L'Excel non dice in quale console siano stati creati schemi e flussi: va verificato che siano in quella online.

**Esempi JSON.** I sette file della cartella sono ora identici a quelli dell'Excel. Il 24/12/2026 ne sono stati corretti due: `ImportazioneBolla` (blocchi riportati dentro `item`, aggiunti nome della provincia, CAP e nazione) e `FatturatoDocItem` (aggiunto `referenceDocuments`). I risultati su `ImportazioneBolla` riportati nelle sezioni 3, 3.1 e 3.3 si riferiscono alla versione precedente. Gli esempi restano comunque anteriori allo swagger: i valori aggiornati sono nelle colonne dell'Excel, non nei JSON. Per lo sviluppo Codetex ha preparato una versione conforme, in `JSON Mercurio - File di esempio/Conformi allo swagger/`: il file `LEGGIMI.md` elenca i valori provvisori.

**Punti da correggere o chiarire nei messaggi in uscita:**

| # | Cosa dice il tracciato | Problema | Come procedere |
|---|---|---|---|
| 1 | `sourceResourceKey` è il BEM sia nel Caricato sia nel Controllato | Lo swagger la vuole univoca tra i documenti dello stesso tipo, e i due messaggi lo sono. Se il BEM è lo stesso, la conta viene rifiutata con 409 | Una chiave per documento, come negli esempi (`CONTA000`, `CONTA001`, `CONTA002`). Per le conte si può valutare BEM più codice distinta |
| 2 | `inboundShipmentLineNumber` è un progressivo (`ROWNUM`) | Dal nome e dagli esempi è la riga della bolla originale. Un progressivo può indicare la riga sbagliata, soprattutto in una conta parziale | Usare il numero di riga salvato dal convertitore all'importazione |
| 3 | `parentResourceId` è il numero della bolla mittente | Lo swagger parla di identificativo della risorsa (`r_100`) | Chiedere al cliente. Il convertitore conserva entrambi |
| 4 | `receivedQuantity` è la somma delle pezze, da calcolare nel JSON | Il convertitore deve saper sommare | Prevedere la somma nel profilo (sezione 6.2) |
| 5 | Attributi della conta tutti come testo (`stringValue`) | Negli esempi altezza, restringimento, accorciamento e bonifico sono numeri (`numberValue`) | Chiedere al cliente il tipo di ciascun attributo |
| 6 | Attributi `bonificoConcesso` e `cimossa` | Assenti negli esempi; l'elenco nel tracciato è ancora aperto | Chiedere al cliente l'elenco definitivo |
| 7 | Spedito senza `quantityUom` | Obbligatorio per lo swagger su ogni riga | Aggiungere la colonna o un valore fisso |
| 8 | Fatturato con `notes` di testata e di riga | Non previste dallo swagger | Non inviarle, salvo diversa indicazione |

### 3.6 Attività interne in corso

Dalla mail interna di fine dicembre 2026. Sono attività separate dal convertitore, ma alcune ne cambiano i dati.

| Attività | A carico di | Effetto sull'integrazione JSON |
|---|---|---|
| Listino delle voci di fatturazione | Walter, Giancarlo | Da qui si ricava l'elenco dei servizi atteso dal cliente (`serviceCode`) |
| Tracciato, package e procedure del fatturato | Walter | Servono le risposte alle domande 18 e 19 |
| Spacchettamento delle matricole solo sui DDT da fornitore | Walter, fattibilità da confermare | Resta nel caricamento bolle, non nel convertitore. Serve sapere come riconoscere queste bolle (domanda 29) |
| Pezza cliente fittizia, riportata su tutte le matricole spacchettate | Walter | Va chiarito chi la genera: se la crea Codetex, il cliente non la conosce e potrebbe non abbinare le conte (domanda 30) |
| Interfacce JSON | Mattia | Questo documento |

---

## 4. Alternative valutate

| Soluzione | Pro | Contro | Esito |
|---|---|---|---|
| **A. JSON dentro `RX_CORE`/`TX_CORE`** | Nessun passaggio intermedio, monitoraggio unico | Il sorgente non è disponibile qui; rischio su tutti i flussi in produzione | Evoluzione futura |
| **B. Convertitore separato** | Servizi e package invariati; vale per ogni cliente; si disattiva senza effetti sugli altri flussi | Un servizio in più da installare e controllare | **Consigliata** |
| **C. Lettura JSON nei package Oracle** (`JSON_TABLE`) | Usa funzioni native | Un package da scrivere per ogni cliente; l'operatore non è autonomo | Scartata |
| **D. Codice dedicato per cliente** | Rapido per il primo | Contrario al requisito 1 | Scartata |
| **E. Intelligenza artificiale che interpreta ogni file** | Poca configurazione | Risultato non sempre identico, difficile da verificare, dati del cliente verso terzi | Scartata per l'elaborazione |

Il motore di conversione va scritto come libreria indipendente. Se un giorno si potrà modificare `RX_CORE`, la stessa libreria e gli stessi profili passano da B ad A senza riconfigurare i clienti.

**Compatibilità con i documenti precedenti.** Il contratto della "soluzione 1" vieta un worker locale che chiami i package. Il convertitore non li chiama e non sostituisce i servizi: trasforma i file e li scambia con il cliente. Resta comunque un componente nuovo, quindi la scelta va approvata. I documenti della "soluzione 1" presuppongono inoltre un catalogo unico: quella premessa non è confermata (sezione 6.3).

---

### 4.1 Se il sorgente dei servizi DEM non è recuperabile

La soluzione B diventa quella definitiva, non un ripiego. Il convertitore usa i servizi solo dall'esterno, tramite due cose già note: **i file che leggono o scrivono** e **la configurazione nella console online**.

| | Il convertitore garantisce | I servizi continuano a fare |
|---|---|---|
| Entrata | Prende il JSON dal cliente, lo valida, consegna un file in un formato già supportato | Prelevano il file, lo caricano in Oracle, lanciano il package |
| Uscita | Prende il file prodotto, ricostruisce il JSON, lo consegna al cliente | Lanciano il package, creano il file, lo depositano |

Due formati risultano già usati in produzione nel monitoraggio del 21/12/2026: **a posizioni in entrata** (log `RX-ImportPositional`) e **CSV in uscita** (`EQ50-01102.csv`). Se in entrata il CSV desse problemi con separatori o virgolette, si passa al formato a posizioni, che non ha separatori. Il profilo JSON non cambia.

**Prove da fare al posto della lettura del sorgente.** Vanno concluse prima di chiudere il blocco 6 del piano (sezione 8), su un flusso di prova autorizzato, creato nella console online. Non dipendono dal cliente:

| # | Prova | Cosa decide |
|---|---|---|
| 1 | RX: file con lettere accentate | Codifica da usare |
| 2 | RX: testo che contiene `;` con e senza virgolette | CSV oppure posizioni |
| 3 | RX: decimali, zero, negativi, campo vuoto | Come scrivere i numeri |
| 4 | RX: data valida, vuota, errata | Come scrivere le date |
| 5 | RX: file con una riga errata su dieci | Se il servizio scarta tutto o carica una parte |
| 6 | RX: stesso file inviato due volte | Se il doppione va bloccato solo dal convertitore |
| 7 | TX: due documenti ravvicinati | Se i file restano separati o si sovrascrivono |
| 8 | TX: valori vuoti, accenti, decimali | Come rileggere il CSV |

Ogni risultato diventa un test automatico del convertitore.

**Cosa si può garantire.** Nessun componente può promettere che ogni file vada a buon fine: un JSON errato o un package che fallisce esistono sempre. Si può garantire che:

- nessun file si perde: l'originale è sempre archiviato;
- nessun file è elaborato a metà o due volte dal convertitore;
- ogni file ha un esito visibile e, se fermo, un avviso;
- dopo un blocco o un riavvio si riprende dal punto giusto.

**Esito finale in entrata.** Il convertitore sa di aver consegnato il CSV, non se il package è andato a buon fine. Due controlli, entrambi senza sorgente:

1. avviso se il CSV resta troppo a lungo nella cartella intermedia (servizio fermo o flusso disattivo);
2. lettura, in sola consultazione, dell'esito della trasmissione. Le tabelle ora sono note: in Mercurio `MRC_TRASMISSIONI` (stato), `MRC_DATITRASMISSIONE` (nome del file) e `MRC_SCARTIHOST` (righe scartate). Il nome univoco del CSV dovrebbe permettere di ritrovare la trasmissione; l'abbinamento va provato.

**Limite attuale:** quelle tabelle sono una copia dei dati online, ferma al 28/12/2026. Il secondo controllo funzionerà solo con la copia periodica dal SQL Server, non ancora realizzata. Le righe scartate restano inoltre visibili solo in giornata: l'esito va letto e salvato entro lo stesso giorno. Fino ad allora vale il primo controllo, con verifica manuale sulla console online.

Questo punto pesa di più con le API: se la conferma al cliente partisse alla consegna del CSV, una bolla poi fallita nel package risulterebbe comunque importata.

**Uscita: cosa serve comunque lato Oracle.** Il convertitore può solo riorganizzare i dati che riceve. Se il JSON richiede un dato (es. conta parziale/totale, distinta, prezzo), il package deve metterlo in una colonna. Per ogni messaggio va quindi verificato, o creato, il package che estrae tutte le colonne. Per Zamasport tre package su quattro risultano fatti (sezione 3.5): resta da controllare che le colonne siano complete e da concludere la fatturazione.

**Recupero del sorgente.** Vale la pena cercarlo anche per la manutenzione ordinaria. Se i servizi fossero scritti in .NET, dai programmi installati sul server si potrebbe ricostruirne gran parte della logica, previa verifica dei diritti sul software.

---

## 5. Esperienza dell'operatore

### 5.1 Schemi: procedura guidata

Nel campo Formato compare **JSON**. Scegliendolo, separatore e posizioni spariscono e parte la procedura.

**Passo 1. Carica gli esempi.** Uno o più file ricevuti dal cliente. Un file non valido viene rifiutato con riga e spiegazione.

**Passo 2. Cosa vuoi importare.** Tre strade:
- campi di uno schema o output esistente (consigliata: i nomi `BAU_*` sono già corretti);
- tracciato di analisi in Excel/CSV, come quello di Zamasport;
- campi proposti dal file.

**Passo 3. Quante righe.** Domanda in italiano: "Crea una riga per ogni: *articolo della bolla* (3 nel file)". Il programma propone l'elenco più probabile.

**Passo 4. Abbina i campi.** Il centro della procedura:

| Campo Codetex | Valore trovato nel file | Dove si trova | Stato |
|---|---|---|---|
| BAU_BOLBOLLAMITTENTE | S01-M01-2026-01-1 | Testata › sourceResourceKey | Confermato |
| BAU_MATLUNGHEZZADIC | 30 | Articolo › quantity | Da confermare |
| BAU_PESOGMLDIC | 5 | Articolo › attributo "pesoLineare" | Da confermare |
| Riga ordine | — | *scegli dal file, oppure valore fisso* | **Obbligatorio, manca** |

Per cambiare un abbinamento si cerca **per valore** ("il numero bolla sul documento è S01-M01…") o per nome. Per ogni campo si può impostare un valore fisso o predefinito, un secondo campo di riserva e il formato di data e numero.

**Passo 5. Verifica.** Tabella con le righe risultanti da *tutti* i file caricati ed elenco degli avvisi: obbligatori vuoti, testi troppo lunghi, date non riconosciute, dati presenti nel file ma non usati. Il profilo si attiva solo senza errori.

### 5.2 Quanto può essere automatico

Le proposte si ordinano così, dalla più affidabile:

1. indicazioni del tracciato, se caricato;
2. nomi uguali o già abbinati in altri profili confermati;
3. dizionario di sinonimi modificabile (`quantity` = quantità = metri);
4. forma del valore (data, numero, codice).

I casi 3 e 4 restano sempre "Da confermare". Un campo con due candidati simili non viene scelto in automatico. In questo modo il secondo cliente con un formato simile richiede solo una verifica; un formato del tutto nuovo richiede alcuni abbinamenti manuali.

Un suggeritore basato su intelligenza artificiale può essere aggiunto in seguito solo a questo passo, mai durante l'elaborazione.

### 5.3 Flussi

La schermata cambia poco. Se lo schema scelto ha un profilo JSON:

- compare il riquadro **Collegamento del cliente**, in cui si sceglie il tipo:
  - *API Flowtique*: ambiente (test o produzione), azienda, tipo di documento, stato da prelevare, prova di accesso;
  - *SFTP o cartella di rete*: percorso, nome dei file (es. `*.json`), prova di accesso;
- la cartella intermedia va indicata uguale a quella del flusso nella console online, da cui `RX_GATEWAY` preleva il CSV. Se il flusso ne ha già una, come quelli Zamasport, si mantiene;
- package, output, mail e pianificazione che valgono per i servizi restano quelli impostati nella console online;
- un riepilogo **"Da riportare nella console online"** elenca cartella, maschera, colonne, separatore e formati, così l'operatore non li ricava a mano;
- se dallo stesso collegamento arrivano documenti diversi, una regola li distingue: "considera solo i file dove `workflowCode` è `ASN01`".

In una sezione **Elaborazioni JSON** si vedono documenti ricevuti e inviati, esito, motivo dello scarto o risposta di errore del cliente, e i pulsanti "Rielabora" e "Reinvia". Le credenziali non si inseriscono né si mostrano nella console.

---

## 6. Funzionamento tecnico

### 6.1 Entrata (RX)

```
API o cartella cliente -> Convertitore -> cartella intermedia -> RX_GATEWAY -> RX_CORE -> package
        JSON               JSON -> CSV       bolla_*.csv            (tutto invariato)
```

Il convertitore ha due parti separate: il **collegamento**, che preleva il JSON, e la **conversione**, uguale per tutti i clienti.

**Collegamento a cartella (SFTP o rete).** A ogni ciclo il convertitore:

1. elenca i file che rispettano la maschera;
2. salta quelli ancora in scrittura (dimensione e data devono essere uguali per due letture consecutive);
3. sposta il file in `lavorazione`, così non viene preso due volte;
4. controlla che non sia già stato elaborato, con impronta del contenuto e chiave documento;
5. valida e converte;
6. scrive il CSV con nome temporaneo e lo rinomina alla fine;
7. archivia l'originale in `elaborati` o `scartati`, registra l'esito e avvisa in caso di errore.

**Collegamento API Flowtique (Zamasport).** Le bolle si prelevano con un *lease*, cioè una prenotazione a tempo (60 minuti se non indicato diversamente):

| Passo | Chiamata | Note |
|---|---|---|
| 1. Accesso | `POST /services/oauth2/token` | Il token si riusa fino alla scadenza |
| 2. Prenotazione | `POST /api/v1/leases` | Filtro su `inbound-shipments`, azienda `01` e stato. Se non c'è nulla, `leaseId` è vuoto |
| 3. Elenco | `GET /api/v1/leases/{leaseId}/items` | Pagine successive, finché `nextCursor` non è vuoto |
| 4. Scarico | `GET /api/v1/leases/{leaseId}/stockmover/inbound-shipments/{resourceId}` | Una chiamata per bolla |
| 5. Archivio | — | Il JSON si salva su disco **prima** di convertirlo; poi valgono i passi 4-7 qui sopra |
| 6. Conferma | **Non definita** | Probabilmente è il messaggio "Caricato", che può cambiare lo stato della bolla con `parentWorkflowStatusOnCreate` |

- **La stessa bolla può arrivare più volte**, per esempio se il lease scade prima della conferma. Il registro delle elaborazioni la riconosce da `resourceId`, `sourceResourceKey` e impronta.
- **Lease scaduto (410):** si crea un nuovo lease. **Stato cambiato (409):** la bolla si salta e si segnala, perché potrebbe essere stata annullata.
- **`resourceId` e numeri di riga vanno conservati.** Il numero di riga è obbligatorio nella conta; il `resourceId` è, con ogni probabilità, il `parentResourceId` richiesto. Li salva il convertitore, così non servono colonne nuove nelle tabelle dei servizi DEM.

Regole importanti:

- **Tutto o niente.** Se una riga è errata si scarta l'intero file: mai una bolla parziale (lato convertitore; per `RX_CORE` vedi prova 5).
- **Polling e non notifiche.** Anche con le API è Codetex a interrogare il cliente: non serve esporre un servizio su Internet. Per le cartelle, `FileSystemWatcher` può perdere eventi quando il suo buffer si riempie, e in rete il buffer è limitato a 64 KB. Un controllo periodico recupera anche i file arrivati a servizio spento.
- **Tempi.** Con i valori del catalogo di riferimento (130 s per le cartelle di rete, 100 s per `RX_CORE`) l'attesa massima è di circa 4 minuti, più l'intervallo del convertitore. I valori effettivi vanno letti nella configurazione della console online.
- **Tipo di collegamento.** API, SFTP oppure rete Windows; SharePoint/OneDrive è escluso. Il tipo si sceglie sul singolo flusso, quindi clienti diversi possono usarne di diversi.
  - **Le API richiedono un connettore per piattaforma:** accesso e lease sono propri di Flowtique. Il connettore si riusa solo con clienti sulla stessa piattaforma; la mappatura dei campi resta generale.
  - **Per i clienti senza API è preferibile SFTP:** è adatto a scambi con l'esterno e separa gli accessi per cliente. La rete Windows va bene se la cartella è interna o in VPN.
  - **Tra convertitore e servizi** si usa sempre una cartella di rete Windows interna, una per flusso.
  - **La cartella del cliente non va configurata anche in `RX_GATEWAY`:** i due programmi si contenderebbero gli stessi file.
  - **Su SFTP** si verifica l'impronta del server, si scarica, si archivia e solo dopo si sposta o elimina l'originale. Se il cliente non concede lo spostamento, il registro delle elaborazioni evita di rileggere lo stesso file.

### 6.2 Uscita (TX)

Lo swagger conferma che `Caricato`, `ControllatoConta*`, `Spedito` e `Fatturato*` sono messaggi che Codetex invia al cliente. Il percorso è inverso:

```
package -> TX_CORE crea CSV -> TX_SENDER -> cartella intermedia -> Convertitore -> API o cartella cliente
```

| Messaggio | `workflowCode` | Chiamata |
|---|---|---|
| Caricato, conta parziale, conta totale | `REC01` | `POST /api/v1/stockmover/inbound-receipts` |
| Spedito | `MOV01` | `POST /api/v1/stockmover/internal-movements` |
| Fatturato | `INV01` | `POST /api/v1/stockmover/service-invoices` |

Due impostazioni del flusso, da controllare nella console online, sono decisive: l'**Accodamento non deve essere "Append"** e ogni documento deve avere un **nome file diverso**. Altrimenti due documenti si mescolano o il secondo sovrascrive il primo. I nomi previsti per Zamasport contengono una chiave (es. `distinta_[key].csv`): va verificato che sia diversa per ogni documento. Su cartella, il JSON va consegnato con nome temporaneo e rinominato alla fine, così il cliente non legge file incompleti; se la consegna fallisce si riprova e si avvisa.

**Invio tramite API.** Prima dell'invio il JSON si controlla con lo swagger. Poi conta la risposta:

| Risposta | Comportamento |
|---|---|
| 201 | Inviato. Si registra il `resourceId` restituito |
| 400 | Dati errati: nessun nuovo tentativo, avviso con il motivo ricevuto |
| 401 o 403 | Un solo nuovo accesso, poi fermo e avviso. Lo swagger non documenta il 401 |
| 409, chiave già presente | Se è la ripetizione di un invio senza risposta, il documento era già arrivato: si chiude come inviato. Altrimenti fermo e avviso |
| 409, passaggio di stato non ammesso | Fermo e avviso |
| Nessuna risposta o errore del server | Nuovi tentativi a intervalli crescenti, con la **stessa** `sourceResourceKey` |

Due regole ne derivano:

- **`sourceResourceKey` va sempre inviata**, anche se facoltativa, e deve essere stabile e diversa per ogni documento: è ciò che evita i doppioni. Oggi il tracciato non lo garantisce tra caricato e conte (sezione 3.5, punto 1).
- **I messaggi della stessa bolla partono in ordine:** caricato, conte parziali, conta totale. Se uno si ferma, i successivi della stessa bolla attendono. Caricato e conte arrivano da cartelle diverse: il convertitore li collega tramite il numero della bolla mittente, presente in entrambi.

La conversione è più complessa dell'entrata, perché da righe piatte bisogna ricostruire l'albero. Il file di esempio del cliente diventa il modello e l'operatore indica:

- quale colonna riempie ogni valore, oppure se è fisso (`"workflowCode": "REC01"`);
- per ogni elenco, quali colonne identificano un elemento (nella conta: articolo, poi pezza);
- per gli attributi codice/valore, quali codici scrivere;
- quali valori recuperare dalla bolla importata (`resourceId`, numero di riga), salvati dal convertitore;
- quali valori sono la somma delle righe di dettaglio: `receivedQuantity` è il totale delle pezze sottostanti (nell'esempio 15 + 5 = 20);
- come tradurre i valori sì/no in `true` e `false` (es. `DIS_SALDO` in `completed`);
- come trattare un valore vuoto: omesso, `null` o `""`.

**Una pezza cliente può diventare più pezze Codetex.** Nella conta la pezza cliente (`skuCode`) raccoglie quindi più IDCDX, ciascuno con i propri metri. Nello spedito invece `skuCode` è direttamente l'IDCDX. Per le bolle da fornitore la pezza cliente può essere fittizia (sezione 3.6).

Testo e numero vanno mantenuti come nell'esempio (`"companyCode": "01"` è testo, `"priority": 3` è un numero). Valori come `completed` parziale/totale o la scelta tra `doc` e `doc_item` sono decisioni gestionali: devono arrivare dal package, non dal convertitore. Per la conta è già così: il package fornisce `DIS_SALDO`. La somma dei metri è l'unico calcolo affidato al convertitore, perché non richiede decisioni.

### 6.3 Due cataloghi separati e formato del CSV

| | Console online | Mercurio |
|---|---|---|
| Database | SQL Server, tabelle `TB_*` | Oracle, tabelle `MRC_*` |
| Chi lo usa | Servizi DEM e console online | Console Mercurio |
| Per il JSON contiene | Schema e flusso **CSV**, con cartella interna, package e pianificazione | Profilo JSON, collegamento con il cliente, elaborazioni |

I due cataloghi non si aggiornano a vicenda e lo stesso id può indicare flussi diversi. Fonte: guida al monitoraggio del 28/12/2026, §1 e §10.2; non è stato ricontrollato per questo documento. Ne derivano quattro regole:

1. **Il flusso CSV si configura nella console online.** Mercurio prepara il riepilogo dei valori da riportare (sezione 5.3), ma non scrive sul SQL Server.
2. **Il profilo contiene il formato esatto del CSV:** ordine e nome delle colonne, intestazione, separatore, virgolette, codifica, fine riga, formato di date e decimali, regola del nome file. Il convertitore usa solo questo, senza leggere lo schema dal catalogo.
3. **Nessun abbinamento per id.** Tra i due cataloghi ci si riferisce a cartella e nome del file.
4. **Un file campione verifica l'allineamento.** Prima di attivare un profilo, e dopo ogni modifica allo schema online, si fa elaborare un CSV campione e si controllano i valori arrivati.

In Mercurio l'operatore vede "JSON", ma in `MRC_SCHEMI` lo schema è salvato come CSV e il profilo sta in tabelle nuove. Il motivo principale non è più il rischio che `RX_CORE` legga un formato sconosciuto, perché non usa quelle tabelle. Restano due ragioni: lo schema in Mercurio corrisponde così a quello da creare online, e non andrà convertito se un giorno Oracle sostituirà il SQL Server.

| Tabella nuova (nomi indicativi) | Contenuto |
|---|---|
| `MRC_JSONPROFILI` | schema collegato, direzione, versione, stato, file di esempio, regola delle righe, regola di riconoscimento, formato del CSV |
| `MRC_JSONREGOLE` | per ogni campo: percorso, collegamento, condizione, valore predefinito, conversione |
| `MRC_JSONCANALI` | per ogni flow data: tipo di collegamento, indirizzo o cartella, ambiente, filtri (azienda, stato) o maschera, cartelle di lavoro, riferimento alle credenziali |
| `MRC_JSONELABORAZIONI` | direzione, file, impronta, chiave documento, `resourceId`, esito, risposta del cliente, tentativi, errori, CSV collegato |
| `MRC_JSONRIFERIMENTI` | per ogni bolla importata: `resourceId`, numero bolla, codice pezza, numero di riga. Serve ai messaggi in uscita |

Il percorso non può stare nel "Nome sorgente" del campo: la console accetta 50 caratteri ([CatalogServices.cs:67](../src/Dem.Anagrafiche/Catalog/CatalogServices.cs)), e un solo testo non descrive collegamenti e condizioni.

La creazione delle tabelle va fatta con uno script approvato, non dal programma, come già avvenuto per quelle del monitoraggio. Va eseguita dopo aver provato il modello del profilo in entrambe le direzioni (sezione 8), per non doverle rifare.

### 6.4 Scelte tecnologiche

| Tema | Scelta | Motivo |
|---|---|---|
| Lettura JSON | `System.Text.Json`, già nel progetto | Rifiuta le chiavi duplicate con `AllowDuplicateProperties = false` (.NET 10). Il BOM iniziale va gestito prima della lettura |
| Numeri | `decimal`, non `double` | Evita errori di arrotondamento. L'attuale `FormatNumber` usa `double` e non va riusato per convertire quantità |
| Regole | Modello proprio e strutturato, non testo JSONPath | Copre i sei casi, si valida e si mostra in italiano. JSONPath standard non collega due elenchi tra loro. La libreria `JsonPath.Net` dalla 3.0 prevede inoltre una quota di mantenimento |
| Convertitore | `BackgroundService` come servizio Windows | Non dipende dai riavvii dell'API; in caso di errore grave Windows può riavviarlo |
| Chiamate API | `HttpClient` di .NET, un connettore per piattaforma | Nessuna libreria esterna. I nuovi tentativi seguono le regole della sezione 6.2, non un automatismo generico |
| Controllo dei messaggi in uscita | Validazione con lo swagger salvato nel profilo | Segnala l'errore prima dell'invio. Libreria da scegliere |
| JSON originale in Oracle | `BLOB` con vincolo `IS JSON` | È l'indicazione Oracle per la 19c. In alternativa resta solo su file |
| SFTP (clienti senza API) | Libreria `SSH.NET` | Supporta la verifica dell'impronta del server. Compatibilità con .NET 10 da confermare all'adozione |
| Credenziali | Rete Windows: account di servizio. SFTP: chiave privata, una per cliente. API: utente, password, `client_id` e `client_secret`, distinti per test e produzione. Tutte protette sul server | Nelle tabelle nuove si salva solo il riferimento. Password, chiavi e token non compaiono mai nei log |

### 6.5 Modifiche previste nel progetto

| Dove | Cosa |
|---|---|
| Nuovo `src/Dem.Json` | Analisi degli esempi, proposte, conversione nei due sensi. Nessuna dipendenza da Oracle o web |
| Nuovo `src/Dem.JsonBridge` | Il convertitore, con un'interfaccia comune per i collegamenti, il collegamento a cartella e il connettore Flowtique |
| `Dem.Anagrafiche/Catalog` | Modelli e validazioni del profilo |
| `Dem.Infrastructure.Oracle` | Le cinque tabelle. La copia di uno schema deve copiare anche il profilo |
| `Dem.Api` | Endpoint per analisi, anteprima, profilo ed elaborazioni |
| `schemas-screen.tsx`, `flows-screen.tsx` | Procedura guidata, riquadro collegamento, elenco elaborazioni. Conviene creare componenti separati: i due file sono già lunghi |
| `tests/` | Gli esempi aggiornati allo swagger, i casi di errore e un server simulato con le risposte previste (201, 400, 403, 409, 410) come test automatici |

**Regola di progetto:** `Dem.Json` non contiene nomi, codici o eccezioni di un cliente. Ciò che cambia tra clienti sta nel profilo; ciò che cambia tra piattaforme sta nel connettore.

---

## 7. Rischi

| Rischio | Contromisura |
|---|---|
| **Quantità divise due volte.** Riusando uno schema con "Fattore" (es. 0,01), un `30` corretto diventerebbe `0,3` | Schema dedicato al flusso JSON, senza fattore, e confronto dei totali in prova |
| **Il separatore dentro un testo.** Una descrizione con `;` sposta tutte le colonne successive | Verificare se `RX_CORE` accetta le virgolette; altrimenti sostituire il carattere o scartare il file |
| **Schema modificato dopo il profilo.** Una modifica nella console online non è visibile in Mercurio | Il formato del CSV è salvato e versionato nel profilo. Dopo ogni modifica online si ripete la prova con il file campione. Dentro Mercurio si controlla che ogni campo abbia la sua regola; se no il file resta in attesa |
| **Flusso configurato solo in Mercurio.** I servizi DEM non lo vedono e il CSV resta nella cartella interna | Riepilogo dei valori da riportare online, prova con il file campione prima dell'attivazione, avviso se il CSV non viene prelevato |
| **Il cliente cambia formato** | I campi nuovi generano un avviso; un campo obbligatorio sparito blocca il file. Nuova versione del profilo, la precedente resta consultabile |
| **Campi della bolla abbinati per ipotesi.** Lo swagger non dice dove siano ordine, stagione e pesi | Nessun abbinamento senza conferma del cliente e una bolla reale |
| **Bolla riproposta o persa** se il lease scade o la conferma parte troppo presto | JSON archiviato prima della conversione, registro dei doppioni, momento della conferma da concordare |
| **Conte non abbinate dal cliente**, se la pezza cliente fittizia è generata da Codetex | Chiarire chi la genera (domanda 30) prima di attivare le conte sulle bolle da fornitore |
| **Conta o fattura errata già inviata.** Non esistono chiamate di modifica o annullamento | Procedura di correzione da concordare. Primo periodo con invio manuale approvato dall'operatore |
| **Conta rifiutata come doppione**, perché caricato e conte usano la stessa chiave | Chiave diversa per ogni documento, controllata prima dell'invio |
| **Conta attribuita alla riga sbagliata della bolla** | Numero di riga preso dalla bolla importata, non un progressivo |
| **Valori in uscita moltiplicati per 100.** I vecchi tracciati lo prevedevano per metri, restringimento e accorciamento | Verificare che i nuovi package scrivano il valore reale (es. 15, non 1500) |
| **Spedizione con pezze di ubicazioni diverse.** Il messaggio prevede una sola origine e una sola destinazione | Un messaggio per ogni origine, oppure documento fermo in attesa di decisione |
| **Invio di prova in produzione** | Ambienti distinti, con indirizzo e credenziali separati e ambiente ben visibile a video |
| **Swagger aggiornato dal cliente** (oggi V1) | Versione dello swagger registrata nel profilo; confronto a ogni nuova versione |
| **Stesso documento inviato due volte** | Contenuto identico: ignorato. Stessa chiave ma contenuto diverso: fermo in attesa di decisione |
| **Scarti invisibili nel monitor online**, che vede solo i CSV. In uscita può risultare "OK" un invio non ancora consegnato al cliente, oppure un file mai partito perché vuoto | Sezione "Elaborazioni JSON" e avviso via mail |
| **Accenti alterati** | Verificare la codifica attesa da `RX_CORE` |
| **File molto grandi o malformati** | Limite di dimensione e profondità, scarto con motivo |

---

## 8. Piano consigliato

Ordine aggiornato il 29/12/2026, per procedere mentre si attendono le risposte del cliente. Il motore in uscita è anticipato: il profilo deve reggere entrambe le direzioni prima di creare le tabelle.

| Blocco | Contenuto | Impegno relativo | Si passa oltre quando |
|---|---|---|---|
| 1. Motore in entrata | Libreria `Dem.Json`: lettura delle sei strutture, validazione, CSV secondo il formato indicato nel profilo | Medio | Una bolla completa produce il CSV atteso; una senza dati obbligatori viene fermata con il motivo |
| 2. Prova di universalità | 2-3 JSON costruiti apposta, con strutture diverse da Zamasport | Piccolo | Funzionano cambiando solo il profilo, senza toccare il codice |
| 3. Motore in uscita | Dal CSV al JSON: raggruppamenti, somme, controllo con lo swagger | Medio-grande | Rigenera le due conte di esempio e supera il controllo |
| 4. Profili | Tabelle Oracle e API, con versioni e copia | Medio | Un profilo si salva, si duplica e si riapre identico |
| 5. Procedura guidata | Schermata Schemi e riepilogo per la console online | Grande | Un operatore che non conosce il JSON configura una bolla da solo |
| 6. Convertitore | Servizio Windows con cartella di rete: archivio, doppioni, ripresa | Medio-grande | Un file passa da JSON a CSV una sola volta, anche dopo un riavvio |
| 7. Connettore Flowtique | Prenotazione, scarico, invio ed errori, su server simulato | Medio-grande | Supera tutte le risposte previste dallo swagger |
| 8. Elaborazioni JSON | Esiti, rielaborazione, approvazione degli invii | Medio | L'operatore vede e sblocca un documento fermo |
| 9. Attivazione Zamasport | Profili definitivi e prove sul server di test, prima la bolla e poi gli invii | Medio | Una bolla reale arriva nel sistema e il cliente valida i messaggi ricevuti |
| 10. Estensioni | SFTP, importazione del tracciato Excel, sinonimi | Variabile | Secondo necessità |

**Cosa può partire subito.** I blocchi 1-8 si possono sviluppare senza le risposte del cliente. Hanno però condizioni interne: il blocco 4 richiede l'approvazione delle tabelle; il blocco 6 richiede gli esiti delle prove della sezione 4.1 prima di essere considerato concluso. Il blocco 9 aspetta il cliente e il flusso CSV nella console online.

**Come si gestiscono le risposte mancanti:**

| Risposta attesa | Dove incide |
|---|---|
| Posizione di ordine, riga ordine e altri dati della bolla; tipo e codici degli attributi; `priority`; unità di misura; `parentResourceId` | Solo profilo |
| `workflowStatus` da filtrare, indirizzi, credenziali, frequenza | Solo configurazione del collegamento |
| Risposta del login, conferma della bolla importata, correzioni e annullamenti | Possibile codice, ma solo nel connettore Flowtique |
| Bolle da fornitore e pezza fittizia | Profilo e package di caricamento bolle, non il motore |

Nessun valore ipotizzato va attivato: finché manca la risposta, il profilo Zamasport resta in bozza.

**Perché due collegamenti.** Realizzare sia la cartella di rete sia le API verifica che la conversione non dipenda da Flowtique. SFTP si aggiunge con il primo cliente che lo richiede.

**Prova di generalità.** Va ripetuta alla fine del blocco 5, configurando dalla procedura guidata almeno un JSON diverso da Zamasport. Se per la mappatura serve modificare codice, il requisito "qualsiasi cliente" non è soddisfatto. Un nuovo connettore è invece ammesso, se il cliente usa API proprie.

Limite da dichiarare: "qualsiasi JSON" significa qualsiasi struttura riconducibile ai sei casi della sezione 3.2. Calcoli gestionali, dati divisi su più file e regole particolari restano nei package, compreso lo "spacchettamento per bolle da fornitore" annotato nel tracciato. Il convertitore esegue solo somme semplici.

---

## 9. Domande aperte

### 9.1 Per Zamasport / Flowtique

Mail inviata al cliente il 28/12/2026, in attesa di risposta. La numerazione qui sotto è quella di questo documento e non coincide con i punti della mail.

**A. Dati della bolla (bloccanti per il profilo)**
1. Dove arrivano bonifico, peso lineare, peso pezza, peso GM2, altezza, stagione e ordine, ora che `skuAdditionalAttribute` non è previsto?
2. In quale campo arriva la riga ordine?
3. Quali campi sono sempre valorizzati?
4. La data bolla è sempre quella del documento `git_reference`?
5. `style` e `color` valgono sia per il fornitore sia per il cliente? Esiste un codice pezza del fornitore?
6. Lunghezza massima di `skuCode`; unità e decimali di metri, pesi, altezza e bonifico.

**B. Prelievo delle bolle**

7. Quale `workflowStatus` va filtrato?
8. Come si conferma una bolla importata? Cosa succede se il lease scade prima?
9. Come arrivano correzioni e annullamenti? `resourceId` e `sourceResourceKey` restano uguali?
10. `resourceId` è solo numerico o del tipo `r_123`?

**C. Caricato e Controllato**

11. `parentResourceId` è il `resourceId` ricevuto o il numero bolla? Il tracciato e gli esempi usano il numero bolla, lo swagger fa pensare al primo.
12. Nel "Caricato" si invia un elenco righe vuoto?
13. Valori di `workflowStatus` e `parentWorkflowStatusOnCreate` per caricato, conta parziale e conta totale.
14. Elenco definitivo degli attributi di conta, con tipo (testo o numero), obbligatorietà, unità e valori ammessi. `bonificoConcesso` e `cimossa` vanno inviati? Per il giudizio l'esempio riporta `Z`, mentre il vecchio tracciato prevedeva `T`, `S`, `R`.

**D. Spedito**

15. Confermate che `WHSCDX` / `MGCDXCDXCHK` è la destinazione e che l'origine è il plant/location ricevuto con la bolla?
16. Nello spedito inviamo come `skuCode` il codice pezza Codetex (IDCDX), lo stesso comunicato nella conta come numero di serie. Va bene?
17. In `movementReason` inviamo la causale del DDT (in passato 8, oppure 11 per i resi). Va bene? Per i resi cambiano `movementType` o destinazione?

**E. Fatturato**

18. Quando usare `doc` e quando `doc_item`? Confermate `doc` = codice distinta e `item` = codice pezza Codetex? Per le fatture in economia si può omettere `costAssignmentDetails`, che lo swagger non rende obbligatorio?
19. `referenceDocuments` va inviato? Con quali tipi?

**F. Regole comuni**

20. `priority`: 10 non è ammesso. Quale valore, oppure si omette?
21. Codici delle unità di misura.
22. Come si corregge o annulla un documento già inviato?
23. `mode=insert` è confermato?

**G. Accessi e prove**

24. `baseUrl` di test e produzione, eventuali VPN o IP da autorizzare.
25. Credenziali per ogni ambiente, tramite canale sicuro.
26. Risposta del login: nome del token, durata, rinnovo, errore a token scaduto.
27. Limiti di chiamate e frequenza di interrogazione consigliata.
28. Esempi JSON aggiornati allo swagger, almeno una bolla reale con più righe e bolle di prova sul server di test.

**H. Bolle da fornitore** (aggiunte dopo la mail interna)

29. Da quale campo si riconosce una bolla che arriva direttamente dal fornitore?
30. Per queste bolle `skuCode` contiene un codice reale o fittizio? Chi lo genera?
31. Nella conta possiamo riportare più pezze Codetex sotto lo stesso `skuCode`, ciascuna con il proprio numero di serie e i propri metri?

### 9.2 Interne

1. **Elenco dei servizi fatturati** (codice, descrizione, unità di misura): il cliente lo sta aspettando. A carico di Walter e Giancarlo, con il listino.
2. Lunghezza di `PEZZA CLIENTE` nello schema e nelle tabelle di destinazione: 10 caratteri non bastano.
3. I nuovi package forniscono tutte le colonne richieste dallo swagger, compresa l'unità di misura dello spedito? I valori sono reali o moltiplicati per 100?
4. Quando una bolla si considera importata: alla consegna del CSV o alla fine del package? Da qui dipende la conferma al cliente.
5. Il server del convertitore può raggiungere Internet in HTTPS? Chi custodisce le credenziali?
6. Disponibilità del sorgente dei servizi DEM (utile, non bloccante).
7. Chi autorizza un flusso di prova nella console online, per la sezione 4.1?
8. Chi autorizza le nuove tabelle nel database Oracle di Mercurio e l'installazione del servizio?
9. Il BEM è lo stesso per caricato e conte della stessa bolla? Se sì, quale chiave si usa per ogni conta?
10. Quando sarà disponibile la vista da cui dipende il package della fatturazione? (Walter)
11. Quando si sostituisce lo schema nei flussi caricato, controllato e spedito?
12. Pezza fornitore mancante: si usa la pezza cliente o un progressivo?
13. Un DDT può contenere pezze di plant o location diversi?
14. Schemi e flussi Zamasport indicati come "fatti" sono nella console online o solo in Mercurio?
15. Chi configura i flussi CSV nella console online e chi li aggiorna se cambia un tracciato?
16. Quando sarà attiva la copia periodica dal SQL Server? Serve per mostrare l'esito finale delle bolle.
17. La pezza cliente fittizia è generata da Codetex o arriva dal cliente? Lo spacchettamento è confermato?

### 9.3 Chiuse con swagger, mail e tracciato

- **SFTP o rete Windows per Zamasport:** nessuno dei due, si usano le API.
- **`REC01`, `MOV01` e fatture sono tutti in uscita:** confermato. Il codice delle fatture è `INV01`.
- **Struttura della bolla:** i blocchi stanno dentro `item`.
- **Codice della singola pezza:** è l'IDCDX, generato da Codetex. Resta da confermarne l'uso nello spedito (domanda 16).
- **Conta parziale o totale:** lo decide il package, tramite `DIS_SALDO`.

---

## 10. Cosa non è stato verificato

- Il comportamento reale di `RX_CORE` e degli altri servizi: il sorgente non è disponibile.
- I valori attuali dei database: formati, tempi di polling, campi dello schema Zamasport già creato.
- La separazione tra i due cataloghi: è ripresa dalla guida al monitoraggio, che la indica come verificata. Qui non è stata ricontrollata.
- L'abbinamento tra il CSV consegnato e la trasmissione registrata dai servizi.
- Le API di Flowtique: il server non è ancora disponibile. Swagger e valori della mail sono stati controllati solo sulla carta.
- La corrispondenza tra swagger e bolle reali: nessuna bolla conforme è stata ancora ricevuta.
- Package, flussi e cartelle indicati come fatti nel tracciato: lo stato è quello scritto nell'Excel. Non è stato controllato nemmeno se forniscono tutti i dati richiesti.
- La conversione in uscita: valutata sui file di esempio, non provata.

## Fonti

- Swagger Flowtique StockMover API, V1 (versione 1.1.1), ricevuto dal cliente
- Mail del cliente con i valori di configurazione
- Tracciati di interscambio Zamasport V2, file Excel completo (salvato il 24/12/2026)
- Mail interna sulla ripartizione delle attività (fine dicembre 2026)
- [Guida al monitoraggio dei flussi](guida-integrazione-data-flow-monitoring.md), 28/12/2026, per i due database e le tabelle delle trasmissioni
- [Novità delle librerie .NET 10](https://learn.microsoft.com/en-us/dotnet/core/whats-new/dotnet-10/libraries)
- [JsonDocument.Parse](https://learn.microsoft.com/en-us/dotnet/api/system.text.json.jsondocument.parse?view=net-11.0)
- [FileSystemWatcher](https://learn.microsoft.com/dotnet/fundamentals/runtime-libraries/system-io-filesystemwatcher)
- [Servizio Windows con BackgroundService](https://learn.microsoft.com/en-us/dotnet/core/extensions/windows-service)
- [Oracle 19c, archiviazione di dati JSON](https://docs.oracle.com/en/database/oracle/oracle-database/19/adjsn/overview-of-storage-and-management-of-JSON-data.html)
- [SSH.NET](https://github.com/sshnet/ssh.net)
- [RFC 9535, JSONPath](https://datatracker.ietf.org/doc/html/rfc9535)
- [JsonPath.Net, note di rilascio](https://docs.json-everything.net/rn-json-path)
