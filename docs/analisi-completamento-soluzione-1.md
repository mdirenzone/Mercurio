# Analisi per agente: completamento soluzione 1

Questo file è il contratto di lavoro per chiudere i punti ancora aperti dopo `docs/analisi-soluzione-1-console-locale-servizi-dem.md`.

Va applicato per intero, nell’ordine indicato. Non ricostruire il motore. Non chiamare i package Oracle dalla console. I package restano eseguiti dai servizi già accesi: `RX_GATEWAY`, `RX_CORE`, `TX_CORE`, `TX_SENDER`.

Non inserire in questo file, nei log o nei commit password, stringhe di connessione, password FTP o password di posta.

`Console:AllowRealExecution` in `src/Dem.Api/appsettings.json` è `false`. Non portarlo a `true` in questo lavoro. Spegnere il flag, da solo, non rende il sistema pronto.

Le cartelle di produzione e i permessi di scrittura non sono compito di questo lavoro: l’utente li fornirà. L’agente non deve inventare percorsi alternativi, non deve tornare a scrivere sotto `App_Data` come se fosse produzione, e non deve dichiarare i file pronti finché i percorsi di produzione non sono raggiungibili.

---

## 1. Obiettivo

Dopo l’applicazione di tutto ciò che segue, e solo dopo che l’utente avrà fornito i permessi sulle cartelle:

1. Il protocollo di test della console online è noto con evidenza e replicato dalla console locale.
2. Un test locale con flusso disattivo e Test ON fa lavorare i servizi sulle cartelle di test. La console locale mostra l’esito del servizio.
3. I criteri finali di attivazione, disattivazione, test e file risultano verificati su un flusso di prova autorizzato.
4. Solo allora, e solo su richiesta esplicita dell’utente, si potrà valutare `AllowRealExecution = true`.

Fuori obiettivo: ottenere i permessi sulle cartelle; home; monitor grafico; aspetto della UI.

---

## 2. Stato già applicato, da non rifare

Questi punti del contratto precedente risultano già nel codice. Non riscriverli se non per correggere un difetto dimostrato.

- Catalogo locale collegabile allo stesso database `MERCURIO` dei servizi, tramite secret `Oracle:ConnectionString`.
- Lettura elenco senza `ALTER TABLE`, senza `UPDATE` massivi, senza seed di lookup e senza seed di `MRC_CONFIGURAZIONI`.
- Conservazione in salvataggio di GUID, common table, contesti gateway/core, schedule run, `DTFL_SSHKEY`, `DTFL_FILE_NAME_HOST_PROCEDURE`, record type e password non reinserita.
- Rifiuto del salvataggio se `FLU_LAST_UPD` è cambiato dopo l’apertura.
- Attivazione e Test ON/OFF scrivono i flag e `FLU_LAST_UPD`.
- Non si attiva un flusso con Test ON.
- Pulsanti di test abilitati solo con flusso disattivo e Test ON.
- `RunTestAsync` non dichiara più riuscito un test in base al solo controllo locale di canale.
- `OracleProcedureExecutor` non è collegato ai package di flusso e, a flag spento, rifiuta l’esecuzione.
- Lettura `all_procedures` con `owner = 'EASY_DEM'` resta una lettura, non una chiamata al package.
- Flag `Console:AllowRealExecution = false`: blocca attivazione, `run-test` e esecuzione procedure.

Cosa il flag **non** risolve, anche se in futuro venisse acceso:

- il protocollo server di `BTN_PUSH`;
- il deposito del file di test;
- la chiave trasmissione TX;
- il passaggio del passo host al servizio;
- la verifica sui monitor e sui file.

---

## 3. Evidenza già raccolta, sola lettura, 21/12/2026

Non ripetere queste letture se il catalogo non è cambiato. Non stampare secret.

Catalogo:

- database `ORCLCDB`, schema `MERCURIO`;
- flusso 24: `FLU_ACTIVE = 1`, `FLU_IS_TEST = 0`, `FLU_TEST_STEP = 0`, `FLU_LAST_UPD = 2026-12-15 10:44:43`;
- nessun flusso non cancellato ha oggi `FLU_IS_TEST = 1`;
- `MRC_TESTFLUSSO` contiene solo righe scritte dalla console locale di sviluppo, tutte con `TSFL_STEP_STATUS_CODE = 1` e `TSFL_STEP_STATUS = 1`. Non usare quelle righe come protocollo della console online;
- `MRC_PASSISTEST` contiene solo Step 1/2/3 del seed locale. I passi host 140/150/155/160/170/180 non stanno in quella tabella;
- nello schema `MERCURIO` non ci sono procedure o package che contengano `BTN_PUSH`. Il protocollo sta nel server della console online, non nel database catalogo;
- documenti: una sola riga viva, root `CONSOLE_FLOW_DOCUMENTS`, path locale `App_Data`. Non è il percorso della console online;
- template Excel vivi: root `MASTER_STORAGE_EXCEL_TEMPLATE`, nome file nel formato `{guid}_{nome originale}`.

Console online `https://mercurio.codetex.com/Source_Code/Pages/Configurations/ConfigFlows.aspx`, osservata senza premere i pulsanti di esecuzione:

| Controllo | Segnale client osservato |
|---|---|
| `btnTest_1` Test Gateway | `Ext.net.directRequest` con `extraParams.BTN_PUSH = 1` |
| `btnTest_2` Preview | `BTN_PUSH = 2` |
| `btnTest_3` senza testo | `BTN_PUSH = 3` |
| `btnTest_4` Test transmission | `BTN_PUSH = 4` |
| `btnTest_5` Test connessione Oracle | `BTN_PUSH = 5` |
| `btnUploadFileRX` Upload file | apre il flusso di upload RX, maschera `loading...` |
| `btnUploadTestFile` Start Test | upload file di test, attesa `Saving data and uploading file...` |
| `btnStarTxTest` Start Test | DirectEvent senza `BTN_PUSH` nel client; usa la finestra `WindowGetTrsKey` / `txtTestTxTrsKey` |
| `BTN_PUSH_HIDDEN` | valore a riposo `-1` |
| `TEST_COUNT` | valore a riposo `0` |
| `ID_TEST_TRANSMISSION_HIDDEN` | valore a riposo `-1` |
| `cmbTestToDo` | combo del passo host; store vuoto a flusso non aperto |

Il click client è noto. Il lavoro server dopo `BTN_PUSH` non è visibile dal browser e non è nel repository. Senza quel lavoro server il protocollo non è chiuso.

---

## 4. Cosa manca

### 4.1 Protocollo di test

Manca tutto il lato server che la console online esegue dopo `BTN_PUSH`:

1. Quali tabelle e colonne scrive, oltre all’eventuale `MRC_TESTFLUSSO`.
2. Quali valori iniziali mette in `TSFL_STEP_STATUS_CODE`, `TSFL_STEP_STATUS`, `FLU_TEST_STEP`, `TEST_COUNT`.
3. Dove deposita il file RX di test: cartella `TEST_RX_FOLDER`, nome file, sottocartella per flusso o per GUID.
4. Come TX usa la chiave di `txtTestTxTrsKey` e la cartella `TEST_TX_FOLDER`.
5. Come il passo host 140/150/155/160/170/180 arriva al servizio. Oggi la console locale lo riceve in `run-test` e lo usa solo come etichetta.
6. Cosa fa `BTN_PUSH = 3`.
7. Come la console online decide che il test è finito: polling di `MRC_TESTFLUSSO`, di `FLU_TEST_STEP`, di `TEST_COUNT`, di un’altra lettura, oppure DirectEvent di refresh.
8. Quale testo o codice mostra in caso di OK e di KO.
9. Se il test connessione Oracle (`BTN_PUSH = 5`) scrive `MRC_TESTFLUSSO` oppure no.
10. Se Preview (`BTN_PUSH = 2`) elabora il file sul servizio oppure resta un’anteprima.

Nel codice locale, oggi:

- `POST /api/flows/{id}/run-test` riceve solo `buttonId` e `hostStep`;
- a flag spento risponde `Esecuzione reale disabilitata` e non scrive;
- a flag acceso, per i pulsanti 1/2/4, aspetta una riga nuova in `MRC_TESTFLUSSO` e, se non arriva, fallisce;
- non deposita file in `TEST_RX` / `TEST_TX`;
- non invia il segnale che la console online manda con `BTN_PUSH`;
- Upload file in `flows-screen.tsx` tiene il file solo in memoria e scrive una riga nel log locale;
- TX non chiede la chiave trasmissione;
- `MoveTestStepAsync` muove `FLU_TEST_STEP` tra 0 e 5: non è il passo host 140–180.

Finché il punto 4.1 non ha evidenza, non implementare il test come se fosse già noto.

### 4.2 File nei percorsi online

Il codice locale è già impostato per scrivere allegati in `MASTER_STORAGE_DOCUMENTS` e template in `MASTER_STORAGE_EXCEL_TEMPLATE`, e per rifiutare la scrittura se la cartella non è scrivibile. Da questa macchina, al 21/12/2026, `E:\DEM SUITE\DOC`, `E:\DEM SUITE\EXCEL_TEMPLATE`, `TEST_RX`, `TEST_TX` e `TEST_PROCESSED` non risultavano raggiungibili.

L’utente fornirà i permessi. Dopo quei permessi restano da fare, e solo allora:

1. Rileggere da `MRC_CONFIGURAZIONI` i percorsi attuali. Non copiarli da questo file se in produzione sono diversi.
2. Verificare lettura di un template già in produzione dalla console locale.
3. Verificare che un allegato o template nuovo, solo su ambiente autorizzato, finisca nello stesso root e nello stesso formato di path della console online.
4. Collegare l’upload del file di test al percorso `TEST_RX_FOLDER` o `TEST_TX_FOLDER` letto dal database, con la stessa regola di nome e sottocartella usata dalla console online.

Non usare `App_Data` come destinazione di produzione.

### 4.3 Criteri finali non verificati

Non sono stati verificati:

1. Apertura della console locale senza scritture sul catalogo, dopo login.
2. Salvataggio a vuoto di un flusso inattivo di prova, con confronto colonna per colonna.
3. Disattivazione locale vista dai servizi sul monitor online.
4. Riattivazione locale vista dai servizi sul monitor online.
5. Test locale eseguito dai servizi, con esito del servizio mostrato in console locale.
6. Evento di esecuzione procedura host sul monitor online prodotto dal servizio, non dalla API locale.
7. File creati in locale nei percorsi che la console online e i servizi già usano.

I punti 3–6 richiedono `AllowRealExecution = true` e un flusso di prova autorizzato. Non eseguirli in questo lavoro. Non attivarli ora.

---

## 5. Precondizioni

1. I servizi di produzione restano accesi e leggono il catalogo di produzione.
2. La API locale punta allo stesso catalogo.
3. `AllowRealExecution` resta `false` per tutta l’implementazione e per tutta la scoperta.
4. Non premere sulla console online Test Gateway, Preview, Test transmission, Test connessione Oracle, Start Test, Upload di test.
5. Non attivare flussi. Non portare Test ON su flussi di produzione.
6. Non salvare flussi di produzione.
7. Non chiamare package `EASY_DEM`.
8. Non inviare mail di prova.
9. Non stampare secret.
10. Usare un flusso inattivo di prova solo quando l’utente lo autorizza per iscritto, e solo dopo aver chiuso la scoperta del protocollo.

---

## 6. Scoperta obbligatoria del protocollo, prima di scrivere codice di test

L’agente si ferma e dichiara il punto aperto se manca evidenza. Non completa con un’ipotesi.

Ordine obbligatorio delle fonti:

1. Sorgente della console online e dei servizi, se l’utente lo consegna. È la fonte primaria. Cercare il gestore DirectEvent di `ConfigFlows` che legge `BTN_PUSH`, `cmbTestToDo`, `FileUploadFieldTestFile`, `txtTestTxTrsKey`, `TEST_COUNT`.
2. Se il sorgente non c’è: traccia SQL in sola lettura di un test online già concluso. Oggi `MRC_TESTFLUSSO` non contiene test online utili. Cercare anche log applicativi dei servizi, file residui in `TEST_RX` / `TEST_TX` / `TEST_PROCESSED` quando quelle cartelle saranno leggibili, e `FLU_TEST_STEP` dei flussi già collaudati.
3. Se né sorgente né traccia bastano: un test autorizzato eseguito dalla console online su un flusso inattivo di prova, confrontando catalogo, file e monitor prima e dopo. Questo passo richiede autorizzazione esplicita. Non farlo di iniziativa. Non farlo su flussi attivi.

Durante la scoperta, in sola lettura e senza premere esecuzione:

1. Aprire sulla console online un flusso RX inattivo e un flusso TX inattivo. Annotare se i pulsanti di test sono disabilitati con Test OFF e con flusso attivo.
2. Annotare i valori di `cmbTestToDo` quando il flusso è aperto.
3. Annotare i campi della finestra upload RX e della finestra chiave TX.
4. Confrontare riga per riga, per quei due flussi, `MRC_FLUSSI`, `MRC_DATIFLUSSO`, `MRC_PIANIFICAZIONI`, `MRC_OUTPUTFLUSSO` con quanto mostra la console online.
5. Verificare in sola lettura se un salvataggio fatto dalla console online cambia `LAST_UPDATE_FLOWS_FRONTEND`. Se non lo cambia, non inventare un handshake e non riscrivere quella chiave.

Output obbligatorio della scoperta, da scrivere in coda a questo file o in un file di evidenza senza secret:

- sequenza esatta RX: upload, Start Test, `BTN_PUSH`, passo host, attesa, lettura esito;
- sequenza esatta TX: chiave, Start Test, `BTN_PUSH = 4` / `5`, attesa, lettura esito;
- tabelle e colonne scritte, con valori prima/dopo;
- percorso e nome del file di test;
- regola di fine test e di timeout;
- ruolo di `BTN_PUSH = 3`;
- se `BTN_PUSH = 5` scrive `MRC_TESTFLUSSO`.

---

## 7. Implementazione, solo dopo la scoperta chiusa

Ogni passo si chiude solo se il suo criterio è vero. `AllowRealExecution` resta `false`.

### Passo A. Contratto API del test

1. Estendere `run-test` oppure aggiungere endpoint dedicati, senza cambiare il significato dei pulsanti online:
   - RX: upload del file di test verso il percorso scoperto;
   - RX: avvio `BTN_PUSH` 1 oppure 2, con passo host 140/150/155/160/170/180;
   - TX: chiave trasmissione e Start Test / `BTN_PUSH` 4;
   - TX: `BTN_PUSH` 5 secondo la regola scoperta.
2. Rifiutare ogni avvio se il flusso è attivo, se Test è OFF, oppure se `AllowRealExecution` è `false`.
3. Non dichiarare OK per un controllo locale di canale.
4. Criterio: a flag spento nessuna di queste API scrive catalogo, non deposita file, non segnala i servizi.

### Passo B. Replica del protocollo server

1. Eseguire, nello stesso ordine della console online, le scritture di catalogo scoperte al capitolo 6.
2. Depositare il file solo nel percorso scoperto, e solo quando le cartelle saranno raggiungibili. Se non lo sono, l’API deve rifiutare l’upload di test. Non ripiegare su `App_Data`.
3. Passare al servizio il passo host. Non limitarsi all’etichetta.
4. Attendere con `COUNT_RETRY_TEST` e `DELAY_RETRY_TEST` letti da `MRC_CONFIGURAZIONI`.
5. Leggere l’esito prodotto dai servizi, con la stessa regola scoperta.
6. Se il servizio non risponde entro i tentativi, il test è fallito. Non scrivere esito OK.
7. Non scrivere `MRC_TESTFLUSSO` con un esito inventato dalla API locale, salvo che la scoperta dimostri che anche la console online lo fa, e allora farlo nello stesso modo.
8. Criterio: a flag spento il codice del protocollo esiste ma non parte. Revisione del codice: nessuna chiamata a package `EASY_DEM`.

### Passo C. UI flussi

1. Upload file RX: inviare il file alla API, non limitarsi al log locale.
2. TX: chiedere la chiave trasmissione prima di Start Test, come `WindowGetTrsKey`.
3. Mostrare l’esito restituito dalla API dopo l’attesa del servizio.
4. Tenere i pulsanti disabilitati se flusso attivo, Test OFF, oppure flag spento.
5. Criterio: a flag spento la UI non può avviare test né attivare un flusso.

### Passo D. File di catalogo, dopo i permessi utente

1. Non modificare i permessi. Attendere che l’utente dichiari le cartelle raggiungibili.
2. Rileggere i percorsi da `MRC_CONFIGURAZIONI`.
3. Verificare lettura di un template di produzione dalla console locale.
4. Criterio: un file già presente in produzione si apre in locale. La scrittura di un file nuovo si verifica solo su ambiente autorizzato, dopo i permessi.

### Passo E. Verifica dei criteri finali, solo su richiesta successiva

Questo passo non si esegue ora. Quando l’utente lo autorizzerà, e solo allora:

1. Tenere pronto un flusso inattivo di prova, `FLU_IS_TEST = 1`, mai un flusso attivo di produzione.
2. Solo su richiesta esplicita, portare `AllowRealExecution` a `true`.
3. Verificare sul monitor online: disattivazione, riattivazione, test eseguito dai servizi, evento `RX-ExecHostProcedure` o equivalente prodotto dal servizio.
4. Confrontare esito e `FLU_TEST_STEP` con lo stesso test lanciato dalla console online sullo stesso flusso di prova.
5. Riportare `AllowRealExecution` a `false` se la verifica fallisce.
6. Criterio: tutti i punti della sezione 8 del contratto precedente sono veri. Se anche uno solo manca, la console locale non funziona come la console online.

---

## 8. File da trattare

- `src/Dem.Infrastructure.Oracle/Catalog/CatalogFlowProcedures.cs`: `RunTestAsync`, upload test, attesa esito.
- `src/Dem.Api/Endpoints/CatalogEndpoints.cs`: contratto `run-test` e upload test.
- `src/Dem.Anagrafiche/Catalog/ICatalogProcedures.cs`, `CatalogServices.cs`, `CatalogModels.cs`.
- `src/dem-web/components/catalogo/flows-screen.tsx`: upload, chiave TX, esito servizio.
- `src/Dem.Infrastructure.Oracle/Catalog/CatalogExcelProcedures.cs` e documenti flusso: solo verifica percorsi, dopo i permessi.
- `src/Dem.Api/appsettings.json`: lasciare `AllowRealExecution` a `false`.

Non toccare `OracleProcedureExecutor` per collegarlo ai package di flusso.

---

## 9. Criterio di chiusura di questo lavoro

Questo lavoro di completamento è chiuso solo se:

1. Il protocollo di test è documentato con una delle tre fonti del capitolo 6.
2. Il codice replica quel protocollo.
3. A flag spento nessun test, nessuna attivazione e nessun package partono.
4. Upload di test e file di catalogo non usano `App_Data` come produzione.
5. I criteri finali di attivazione e test restano dichiarati non verificati finché l’utente non autorizza la verifica.
6. `AllowRealExecution` è ancora `false`.

Se manca il sorgente, manca la traccia e manca l’autorizzazione al test online di prova, l’agente si ferma al capitolo 6 e non implementa il Passo B.

---

## 10. Divieti

- Non portare `AllowRealExecution` a `true`.
- Non premere i pulsanti di esecuzione della console online.
- Non implementare la soluzione 2: niente worker locale che chiama i package.
- Non chiamare `BOLLE_IN`, `PATOU`, `HUGOBOSS` o altri package dalla console.
- Non inventare il lavoro server di `BTN_PUSH`.
- Non usare le righe locali di `MRC_TESTFLUSSO` come prova del protocollo online.
- Non dichiarare il test riuscito in base a un controllo locale.
- Non ripiegare su `App_Data` per file di produzione o di test.
- Non fare test su flussi attivi di produzione.
- Non stampare secret.

---

## 11. Riferimenti

- Contratto precedente: `docs/analisi-soluzione-1-console-locale-servizi-dem.md`
- Test locale: `src/Dem.Infrastructure.Oracle/Catalog/CatalogFlowProcedures.cs`
- Endpoint: `src/Dem.Api/Endpoints/CatalogEndpoints.cs`
- UI: `src/dem-web/components/catalogo/flows-screen.tsx`
- Flag: `src/Dem.Api/appsettings.json`, `Console:AllowRealExecution`
- Console online: `https://mercurio.codetex.com/Source_Code/Pages/Configurations/ConfigFlows.aspx`
