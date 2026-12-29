# Analisi per agente: soluzione 1

Console locale allineata al catalogo letto dai servizi DEM di produzione.

Questo file è il contratto di lavoro. Va applicato per intero, nell’ordine indicato. Non ricostruire il motore. Non chiamare i package Oracle dalla console. I package restano eseguiti dai servizi già accesi: `RX_GATEWAY`, `RX_CORE`, `TX_CORE`, `TX_SENDER`.

La console locale deve diventare un secondo front end dello stesso catalogo che quei servizi già leggono. Se una scrittura locale differisce da quella della console online `https://mercurio.codetex.com/`, i servizi elaborano dati sbagliati oppure non vedono la modifica.

Non inserire in questo file, nei log o nei commit password, stringhe di connessione, password FTP o password di posta.

---

## 1. Obiettivo

Dopo l’applicazione di tutto ciò che segue:

1. La console locale legge e scrive lo stesso database catalogo usato dalla console online e dai servizi DEM.
2. Un flusso creato, modificato, attivato, disattivato, messo in test o pianificato dalla console locale viene visto dai servizi come se fosse stato salvato dalla console online.
3. I test lanciati dalla console locale fanno lavorare i servizi sulle cartelle di test e attendono il loro esito. La console non dichiara da sola che il test è riuscito.
4. L’esecuzione reale dei package sullo schema `EASY_DEM` dello stabilimento continua a essere fatta dai servizi, non dall’API locale.

Fuori obiettivo: home, monitor grafico, menu a tendina al posto del testo libero, aspetto della UI. Restano obbligatori solo se servono a scrivere o leggere il catalogo nel modo descritto qui.

---

## 2. Architettura da rispettare

```
Console online  ----\
                     +--> database catalogo MERCURIO (tabelle MRC_*)
Console locale  ----/              |
                                   v
                     RX_GATEWAY, RX_CORE, TX_CORE, TX_SENDER
                                   |
                                   v
                     Oracle di stabilimento, utente EASY_DEM
                     package indicati sul flusso e sul flow data
```

Regole:

- La console configura. I servizi eseguono.
- Ogni stabilimento ha la propria stringa Oracle in `MRC_STABILIMENTI.STB_ORACLE_CONNECTION_STRING`. L’utente osservato è `EASY_DEM`. Cambia l’host del database, non il nome utente. Non esistono utenti `PO_EASY_DEM` o `AR_EASY_DEM` in anagrafica: `PO` e `AR` sono codici stabilimento.
- Se `MRC_FLUSSI.FLU_ORACLE_CONNECTION_STRING` è valorizzata, quella stringa prevale sulla stringa dello stabilimento. Se è vuota, vale la stringa dello stabilimento del flusso. Se lo stabilimento ha `STB_PLANT_MASTER_CODE` e non ha una propria stringa, il servizio usa la regola di master già in produzione: non inventarla. Prima di cambiare una stringa, leggere il valore attuale e confrontarlo con la console online.
- I nomi procedura sono testo salvato, non chiamate:
  - flusso: `FLU_SP_HOST_INFO_MASTER`
  - flow data: `DTFL_HOST_PROCEDURE`, `DTFL_CHK_HOST_PROCEDURE`, `DTFL_SP_HOST_MAIL_INFO`, `DTFL_FILE_NAME_HOST_PROCEDURE`
- La console locale oggi elenca `all_procedures` con `owner = 'EASY_DEM'`. Questa lettura può restare. Non deve diventare una chiamata al package.

Servizi e chiavi in `MRC_CONFIGURAZIONI` che li governano, valori osservati sulla console online il 21/12/2026:

| Chiave | Ruolo | Valore osservato |
|---|---|---|
| `LAST_UPDATE_FLOWS_BKEND` | data-ora in cui il gateway ha caricato i flussi | `2019-03-28T17:25:00` |
| `LAST_UPDATE_FLOWS_FRONTEND` | data-ora in cui il front end ha aggiornato i flussi | `2019-03-28T17:25:01` |
| `RX_GATEWAY_POLLING_FREQUENCY_FTP` | polling FTP | `100000` |
| `RX_GATEWAY_POLLING_FREQUENCY_SFTP` | polling SFTP | `120000` |
| `RX_GATEWAY_POLLING_FREQUENCY_MAIL_POP` | polling mail | `90000` |
| `RX_GATEWAY_POLLING_FREQUENCY_SHARESMB` | polling share | `130000` |
| `RX_GATEWAY_POLLING_FREQUENCY_SCHEDULER` | timer scheduler | `15000` |
| `RX_GATEWAY_POLLING_FREQUENCY_TEST` | polling test | `35000` |
| `RX_CORE_POLLING_FREQUENCY_PRIORITY_1` | elaborazione file piccoli | `100000` |
| `RX_CORE_POLLING_FREQUENCY_PRIORITY_2` | elaborazione file grandi | `200000` |
| `RX_CORE_TEST_INTERVAL` | test RX | `600000` |
| `TX_CORE_POLLING_FREQUENCY_PROCESS_TX` | creazione file da host | `90000` |
| `TX_CORE_TEST_INTERVAL` | test TX | `5000` |
| `TX_CORE_SCHEDULER_INTERVAL` | processi schedulati | `92000` |
| `TX_SENDER_FREQUENCY_TX` | invio trasmissioni | `50000` |
| `COUNT_RETRY_TEST` | tentativi di attesa fine test | `5` |
| `DELAY_RETRY_TEST` | pausa tra i tentativi, in ms | `5000` |
| `MASTER_RX_FOLDER` | cartella RX | percorso UNC di produzione |
| `MASTER_TX_FOLDER` | cartella TX | percorso UNC di produzione |
| `MASTER_RX_FOLDER_DISCARDED` | scarti RX | percorso UNC di produzione |
| `MASTER_PROCESSED_FOLDER` | file elaborati | percorso UNC di produzione |
| `TEST_RX_FOLDER` | RX di test | percorso UNC di produzione |
| `TEST_TX_FOLDER` | TX di test | percorso UNC di produzione |
| `TEST_PROCESSED_FOLDER` | test elaborati | percorso UNC di produzione |
| `MASTER_STORAGE_DOCUMENTS` | allegati flusso | percorso del server DEM |
| `MASTER_STORAGE_EXCEL_TEMPLATE` | template Excel | percorso del server DEM |
| `MASTER_RX_TABLE` | tabella RX di default | `TB_RX_COMMON` |
| `DEM_PROCES` | radice DEM | percorso del server DEM |

I valori numerici e i percorsi vanno letti dal database collegato, non copiati da questa tabella se in produzione sono diversi. La tabella serve a sapere quali chiavi i servizi usano.

Fatto osservato, da non ignorare: sulla console online, il 21/12/2026, `LAST_UPDATE_FLOWS_FRONTEND` e `LAST_UPDATE_FLOWS_BKEND` sono ancora ai valori del 2019, mentre i flussi di produzione risultano elaborati lo stesso giorno. Quindi oggi i servizi non dipendono da un aggiornamento continuo di quelle due chiavi. La console locale deve comunque:

1. non sovrascrivere quelle chiavi con i valori di seed;
2. aggiornare `FLU_LAST_UPD` a ogni modifica di flusso;
3. dopo il collegamento al catalogo di produzione, verificare in sola lettura se un salvataggio fatto dalla console online cambia `LAST_UPDATE_FLOWS_FRONTEND`. Se lo cambia, la console locale deve fare lo stesso aggiornamento, con lo stesso formato `yyyy-MM-ddTHH:mm:ss`. Se non lo cambia, non inventare un handshake diverso e non riscrivere le due chiavi.

---

## 3. Precondizioni obbligatorie

Prima di qualsiasi modifica di codice:

1. I servizi `RX_GATEWAY`, `RX_CORE`, `TX_CORE`, `TX_SENDER` restano quelli di produzione, accesi, e continuano a leggere il catalogo di produzione.
2. `Oracle:ConnectionString` della API locale deve puntare allo stesso database catalogo letto da quei servizi e dalla console online. Una copia locale, un altro SID o un altro schema non realizzano la soluzione 1.
3. La macchina che esegue la API locale deve raggiungere quel database. I servizi, non la console, devono raggiungere gli Oracle `EASY_DEM` degli stabilimenti e le cartelle UNC elencate sopra.
4. Non usare la console locale sul catalogo di produzione finché i punti della sezione 8 non sono chiusi. Un salvataggio locale oggi può azzerare campi che i servizi leggono.
5. Non eseguire test, attivazioni o salvataggi di prova su flussi di produzione attivi. Usare un flusso inattivo, con `FLU_IS_TEST = 1`, e solo dopo aver replicato il protocollo di test.
6. Non lanciare `EnsureLookupsAsync`, seed di `MRC_CONFIGURAZIONI`, `ALTER TABLE` o `UPDATE` massivi sul catalogo di produzione. Il codice locale oggi li esegue in lettura elenco. Vanno disattivati quando il database non è vuoto.
7. Due console non devono salvare lo stesso flusso insieme. Prima di un salvataggio locale, rileggere `FLU_LAST_UPD`. Se è cambiato dopo l’apertura, rifiutare il salvataggio.

---

## 4. Scoperta obbligatoria, sola lettura, prima di scrivere codice

Il sorgente dei servizi e della console online non è in questo repository. Il protocollo esatto di test non è visibile dal solo browser: i pulsanti online inviano `BTN_PUSH` al server e il server parla con i servizi. L’agente che implementa deve chiudere questi punti con evidenza, senza salvare e senza lanciare test:

1. Confermare che la connection string locale e quella della console online aprono lo stesso catalogo: stesso numero di flussi, stesso `FLU_ID` 24, stessa `FLU_LAST_UPD`.
2. Leggere `MRC_CONFIGURAZIONI` e confrontare ogni chiave della sezione 2 con la pagina Configuration della console online. Non stampare password (`MPSW`, `WINSCP_PWD`).
3. Per un flusso RX inattivo e un flusso TX inattivo, confrontare riga per riga `MRC_FLUSSI`, `MRC_DATIFLUSSO`, `MRC_PIANIFICAZIONI`, `MRC_OUTPUTFLUSSO`, `MRC_SCHEMI`, `MRC_CAMPISCHEMA`, `MRC_OUTPUT`, `MRC_CAMPIOUTPUT` con quanto mostra la console online.
4. Elencare le colonne di quelle tabelle con `ALL_TAB_COLUMNS`. Se una colonna esiste in database e non è mappata nel progetto locale, mapparla in sola conservazione: la console locale non deve azzerarla al salvataggio.
5. Osservare sulla console online, senza premere i pulsanti di esecuzione, le condizioni in cui i test sono abilitati. Osservato il 21/12/2026: sul flusso 24 attivo i test sono disabilitati; sul flusso 114 inattivo e con Test OFF i pulsanti Test Gateway, Preview, Test connessione Oracle e Test trasmissione sono ancora disabilitati. Quindi Test ON è necessario. Verificare anche che il flusso debba essere disattivo.
6. Recuperare il protocollo di test da una di queste fonti, in quest’ordine: sorgente della console online e dei servizi, se viene consegnato; altrimenti traccia SQL in sola lettura di un test già concluso (`MRC_TESTFLUSSO`, `FLU_TEST_STEP`, `FLU_IS_TEST`, file nelle cartelle `TEST_RX` / `TEST_TX` / `TEST_PROCESSED`); altrimenti un test autorizzato su un flusso inattivo di prova, eseguito dalla console online, confrontando lo stato del catalogo prima e dopo. Senza uno di questi tre riscontri non implementare il test locale come se fosse già noto.
7. Verificare dove la console online scrive allegati e template Excel: `DCFL_FILE_ROOT`, `DCFL_FILE_PATH`, `TEXC_FILE_ROOT`, `TEXC_FILE_NAME`. La console locale oggi scrive file sotto `App_Data` della API. I servizi e la console online leggono i percorsi di `MASTER_STORAGE_DOCUMENTS` e `MASTER_STORAGE_EXCEL_TEMPLATE`. Se i root online non coincidono con `CONSOLE_FLOW_DOCUMENTS` e con la cartella locale, la console locale deve scrivere negli stessi root e negli stessi percorsi della console online.

Finché un punto di questa sezione non ha evidenza, l’agente si ferma e lo dichiara. Non completa il punto con un’ipotesi.

---

## 5. Contratto del catalogo che i servizi leggono

Flag Oracle: `NUMBER(1)`, valori `0` e `1`. Mai `TRUE`/`FALSE`. Cancellazione logica: `*_DELETED = 1`. I servizi devono vedere solo righe con `DELETED = 0`. `HIDDEN` e `SYSTEM` vanno conservati.

### 5.1 `MRC_FLUSSI`

Colonne mappate oggi e da mantenere coerenti:

| Colonna | Significato per i servizi |
|---|---|
| `FLU_ID` | id flusso |
| `FLU_DESCRIPTION` | descrizione |
| `FLU_ID_FLOW_TYPE` | 1 file singolo, 2 file multipli, 3 preelaborazione, 4 tipi record |
| `FLU_ID_COMPANY`, `FLU_ID_PLANT`, `FLU_ID_ACTOR`, `FLU_ID_DOC_TYPE` | contesto |
| `FLU_ID_DELIVERY_TYPE` | 1 RX, 2 TX, 3 PO |
| `FLU_ORACLE_CONNECTION_STRING` | override; vuoto = stringa stabilimento |
| `FLU_SP_HOST_INFO_MASTER` | nome procedura info master |
| `FLU_COMMON_TABLE` | tabella RX; in creazione la console locale imposta `TB_RX_COMMON` |
| `FLU_GUID` | GUID flusso |
| `FLU_APPLICATION_ID_CONTEXT_GATEWAY` | contesto gateway; oggi la console locale non lo scrive e non deve azzerarlo |
| `FLU_APPLICATION_ID_CONTEXT_CORE` | contesto core; stessa regola |
| `FLU_IS_NOT_MAIL`, `FLU_IS_NOT_MAIL_KO`, destinatari, oggetto, corpo | notifica |
| `FLU_TEST_STEP` | passo test |
| `FLU_LAST_UPD` | ultima modifica; aggiornare sempre |
| `FLU_ACTIVE` | 1 = i servizi elaborano il flusso |
| `FLU_DELETED` | 1 = flusso cancellato |
| `FLU_IS_SCHEDULED` | 1 = usare `MRC_PIANIFICAZIONI` |
| `FLU_IS_TEST` | 1 = modalità test |
| `FLU_SCHED_NEXT_RUN_TIME`, `FLU_SCHED_LAST_RUN_TIME`, `FLU_SCHED_CURRENT_RUN_TIME` | li aggiornano i servizi; la console non deve azzerarli |
| `FLU_IS_TX_MANUAL` | consegna manuale TX |
| `FLU_PROGR_TYPE`, `FLU_INDEX_INSERT`, `FLU_NOT_MAIL_LAST_TIME` | mappati; conservarli |

Regole di scrittura flusso:

- Creazione: `FLU_ACTIVE = 0`, `FLU_DELETED = 0`, `FLU_TEST_STEP = 0`, nuovo `FLU_GUID`, `FLU_COMMON_TABLE = 'TB_RX_COMMON'`, `FLU_LAST_UPD = SYSDATE`.
- Modifica: non rigenerare il GUID. Non toccare i tre campi schedule run. Non toccare i contesti gateway/core se la console online non li espone in modifica.
- Attivazione: solo `FLU_ACTIVE` e `FLU_LAST_UPD`. Un flusso attivo viene preso dai servizi. Non attivare un flusso di prova.
- Test ON/OFF: solo `FLU_IS_TEST` e `FLU_LAST_UPD`.
- Cancellazione: `FLU_DELETED = 1`, non `DELETE`.
- Clone: nuovo id, nuovo GUID, `FLU_ACTIVE = 0`, copiare flow data, password di origine e override Oracle, come fa già `CloneFlowAsync`. Poi applicare le stesse regole di conservazione campi.
- RX: `FLU_IS_TX_MANUAL = 0`.

### 5.2 `MRC_DATIFLUSSO`

| Colonna | Significato |
|---|---|
| `DTFL_ID_FLOW` | flusso |
| `DTFL_ID_SCHEMA` | schema di lettura |
| `DTFL_ID_OUTPUT` | output RX; in TX la console locale lo azzera |
| `DTFL_PROGR` | ordine |
| `DTFL_ID_RECORD_TYPE` | 1, 2, 3 oppure 6; un salvataggio non deve azzerarlo se la UI non lo modifica |
| `DTFL_ID_TRANSFER_TYPE` | 1 FTP, 2 SFTP, 3 IMAP/POP, 4 SHARE SMB, 5 ND |
| `DTFL_SOURCE_NAME`, `DTFL_SOURCE_PATH`, `DTFL_SOURCE_USERNAME`, `DTFL_SOURCE_PASSWORD` | canale |
| `DTFL_SSHKEY` | chiave SFTP; oggi non è nel form locale e non va azzerata |
| `DTFL_KEY_FILE` | maschera file |
| `DTFL_HOST_PROCEDURE` | package eseguito da RX_CORE |
| `DTFL_CHK_HOST_FLAG`, `DTFL_CHK_HOST_PROCEDURE` | controllo host |
| `DTFL_SP_HOST_MAIL_INFO` | procedura mail |
| `DTFL_FILE_NAME_HOST_PROCEDURE` | oggi non è nel form locale e non va azzerata |
| `DTFL_DESTINATION` | destinazione RX, osservata ad esempio `DEM_RXDATA` |
| `DTFL_ID_DESTINATION_TYPE` | in RX la console locale scrive 5 |
| `DTFL_FILE_ENCODE`, `DTFL_FILE_APPEND`, `DTFL_ACCEPT_EMPTY_FILE` | TX |
| `DTFL_MAIL_TO` e campi mail | TX mail |
| `DTFL_IS_ESTRAZIONE` | estrazione Excel |
| `DTFL_ACTIVE`, `DTFL_DELETED` | il flow data cancellato resta in tabella con `DELETED = 1` |

Password canale: stringa vuota in modifica significa “non cambiare”. `ClearPassword` significa azzerare. Non restituire la password nelle API di lettura.

### 5.3 Schema, output, mapping

I servizi leggono:

- `MRC_SCHEMI`: formato, separatore, header, terminatore CSV, template Excel, identificatore tipo record.
- `MRC_CAMPISCHEMA`: posizione, nome, nome origine, tipo, inizio, lunghezza, obbligatorio, separatori, formato data, decimali, skip, align, trim, factor, posizione meno, chiave, tipo record, valore fisso, filler, header.
- `MRC_OUTPUT`, `MRC_CAMPIOUTPUT`.
- `MRC_OUTPUTFLUSSO`: copia per flusso di campo schema, posizione, nome output, valore fisso.

Ogni salvataggio di schema, campo, output o mapping aggiorna `LAST_UPD` della riga e non cancella fisicamente. Un flusso che usa uno schema disattivato non deve restare attivo se la console online in quel caso disattiva i flussi: il codice locale già disattiva i flussi quando si chiede `disableUsingFlows`. Verificare che la console online faccia lo stesso prima di usarlo in produzione.

### 5.4 Pianificazione `MRC_PIANIFICAZIONI`

`PIAN_ID_ITEM` = id flusso. Codifica già presente in `CatalogRules.EncodeSchedule`, da non cambiare senza confronto con una riga salvata dalla console online:

- `PIAN_FREQ_TYPE`: 4 giornaliero, 8 settimanale, 16 mensile.
- Settimanale: `PIAN_FREQ_INTERVAL` è maschera bit, domenica 1, lunedì 2, martedì 4, mercoledì 8, giovedì 16, venerdì 32, sabato 64. `PIAN_FREQ_RECURRENCE_FACTOR` è ogni N settimane.
- Mensile per giorno: interval = giorno, relative = 0, factor = ogni N mesi.
- Mensile “the”: relative = ordinale, interval = giorno della settimana, factor = ogni N mesi.
- `PIAN_FREQ_SUBDAY_TYPE`: 1 una volta, 2 secondi, 4 minuti, 8 ore.
- Date `yyyyMMdd`. Senza fine: `99991231`.
- Ore `HHmmss`.
- `PIAN_LAST_CHK_DATE`: in inserimento la console locale lo imposta a now; in modifica non azzerarlo se già valorizzato.

La console non calcola `FLU_SCHED_NEXT_RUN_TIME`. Lo fa il servizio scheduler.

### 5.5 Stabilimenti, contatori, configurazioni

`MRC_STABILIMENTI` deve restare la fonte di:

- `STB_ORACLE_CONNECTION_STRING`
- `STB_PLANT_MASTER_CODE`
- `STB_LOCAL_XML_QUEUE_PATH`
- caselle RX e TX, server, porta, utente, password
- `STB_ACTIVE`

`MRC_CONTATORI` è chiave univoca stabilimento + attore + tipo documento. I servizi usano `CNT_PROGR`. La console locale può modificarlo solo come la console online. Non azzerarlo in un salvataggio di flusso.

`MRC_CONFIGURAZIONI`: aggiornare `CFG_VALUE` della riga esistente. Non reinserire il seed se la tabella ha già righe. Il seed locale contiene valori storici e percorsi di produzione: inserirlo su un database già popolato è vietato; inserirlo su produzione anche se vuota va fatto solo dopo confronto con la console online.

### 5.6 Test `MRC_TESTFLUSSO` e `MRC_PASSISTEST`

`MRC_TESTFLUSSO` ha `TSFL_ID_FLOW`, `TSFL_ID_TEST_BUTTON`, `TSFL_STEP_STATUS_CODE`, `TSFL_STEP_STATUS`, `TSFL_LAST_UPD`.

Pulsanti online osservati:

| `BTN_PUSH` | Pulsante | Direzione |
|---|---|---|
| 1 | Test Gateway | RX |
| 2 | Preview | RX |
| 3 | pulsante senza testo, nascosto | da chiarire nella scoperta |
| 4 | Test transmission | TX |
| 5 | Test connessione Oracle | TX |

Passi host RX osservati nel combo online: 140 elaborazione dati, 150 inserimento dati DEM, 155 senza etichetta, 160 inserimento dati HOST, 170 controllo dati HOST, 180 esecuzione procedura HOST. Il valore scelto va passato al test come fa la console online. Non basta anteporre l’etichetta a un messaggio locale.

Upload file di test online: direct request con maschera di attesa, poi il file entra nel percorso di test del servizio. TX: finestra chiave trasmissione e Start Test.

Attesa fine test online, dai valori di configurazione: fino a `COUNT_RETRY_TEST` letture, intervallate da `DELAY_RETRY_TEST` millisecondi. La console locale deve usare i valori letti da `MRC_CONFIGURAZIONI`, non costanti nuove.

La console locale oggi, in `RunTestAsync`, fa altro: controlla che il flow data esista, che la host procedure sia piena, apre la connessione Oracle oppure la porta del canale, scrive subito `MRC_TESTFLUSSO` con esito proprio, e torna. Questo esito non è l’esito dei servizi. Va sostituito dal protocollo della sezione 4 punto 6.

Preview locale di schema e file può restare come anteprima di sola lettura. Non deve sostituire il Preview `BTN_PUSH = 2` quando l’utente chiede il test del flusso.

---

## 6. Stato attuale del progetto locale che impedisce la soluzione 1

File da trattare:

- `src/Dem.Api/appsettings.json`: connection string vuota. Va valorizzata solo nei secret, verso il catalogo di produzione.
- `src/Dem.Infrastructure.Oracle/Catalog/CatalogSeed.cs`: a ogni primo elenco esegue `ALTER TABLE` e `UPDATE` su `MRC_DATIFLUSSO` e `MRC_CAMPISCHEMA`, e inserisce lookup se le tabelle sono vuote.
- `src/Dem.Infrastructure.Oracle/Catalog/ConfigurationProcedures.cs`: se `MRC_CONFIGURAZIONI` è vuota inserisce il seed.
- `src/Dem.Infrastructure.Oracle/Catalog/CatalogFlowProcedures.cs`:
  - `SaveFlowAsync`, `SetFlowActiveAsync`, `SetFlowTestAsync`, `DeleteFlowAsync`, mapping, documenti: non aggiornano `LAST_UPDATE_FLOWS_FRONTEND`.
  - `ApplyFlow` non conserva esplicitamente i contesti gateway/core; EF li lascia se non vengono assegnati. Non aggiungere assegnazioni che li azzerano.
  - `ApplyFlowData` riscrive molti campi. I campi assenti dal payload diventano null o false. Il payload deve sempre riportare i valori letti, compresi `recordTypeId`, `fileEncode`, password non modificata.
  - `RunTestAsync` non avvia i servizi.
  - documenti flusso: file in `App_Data/flow-documents`, root `CONSOLE_FLOW_DOCUMENTS`.
- `src/Dem.Infrastructure.Oracle/Catalog/CatalogExcelProcedures.cs`: file in `App_Data/excel-templates`, root `MASTER_STORAGE_EXCEL_TEMPLATE`. Il root dichiarato non coincide con la cartella fisica locale.
- `src/Dem.Infrastructure.Oracle/OracleProcedureExecutor.cs`: non va collegato ai package di flusso.
- `src/dem-web/components/catalogo/flows-screen.tsx`: i test sono abilitati se il flusso è disattivo, anche con Test OFF. Online, con Test OFF, i pulsanti restano disabilitati. `run-test` mostra un esito locale.

Cosa è già compatibile e va conservato:

- mapping tabelle e colonne `MRC_*`;
- flag 0/1;
- cancellazione logica;
- password e stringhe Oracle non restituite in elenco;
- override connessione flusso, altrimenti stabilimento;
- codifica schedule;
- creazione flusso disattivo;
- blocco test se il flusso è attivo, lato API.

---

## 7. Modifiche da applicare, in ordine

Ogni passo si chiude solo se il criterio di quel passo è vero.

### Passo A. Collegamento

1. Impostare il secret `Oracle:ConnectionString` sul catalogo di produzione.
2. Avviare API e console locale.
3. Criterio: elenco flussi locale e console online mostrano gli stessi id, descrizioni, stabilimenti, `Sp info master` e stato attivo/test. Nessuna scrittura.

### Passo B. Togliere le scritture implicite

1. `EnsureExtractionColumnAsync` e `EnsureSchemaHeaderColumnAsync`: se la colonna esiste, non eseguire `UPDATE` delle righe null. Se la colonna manca, fermarsi e non alterare produzione da soli.
2. `EnsureLookupsAsync`: non inserire lookup se le tabelle hanno già righe. Se una lookup di produzione differisce dal seed locale, vince la produzione.
3. `ConfigurationProcedures.ListAsync`: non inserire il seed se esiste almeno una riga.
4. Criterio: aprire elenco flussi, schemi e configurazioni dalla console locale non cambia `FLU_LAST_UPD`, non cambia `CFG_VALUE`, non esegue DDL.

### Passo C. Conservazione in ogni salvataggio

1. Prima del salvataggio, rileggere la riga. Se `FLU_LAST_UPD` è diverso da quello aperto in UI, rifiutare.
2. Aggiornare solo i campi che la console online aggiorna per quella azione.
3. Conservare almeno: GUID, common table se già valorizzata, contesti gateway e core, index insert, progr type, mail last time, schedule next/last/current, `DTFL_SSHKEY`, `DTFL_FILE_NAME_HOST_PROCEDURE`, `DTFL_ID_RECORD_TYPE` quando il form non lo modifica, password canale non reinserita.
4. Flow data tolto dalla UI: `DTFL_DELETED = 1`, non delete fisico.
5. Dopo ogni scrittura che i servizi devono vedere: `FLU_LAST_UPD` e audit `USERUPD` / `DATAUPD` come già fa `RegistryGateway`.
6. Solo se la scoperta dimostra che la console online aggiorna `LAST_UPDATE_FLOWS_FRONTEND`, aggiornare quella chiave nello stesso formato, dopo il commit del flusso.
7. Criterio: salvare dalla console locale un flusso inattivo di prova, senza cambiarne i valori, lascia identiche tutte le colonne della sezione 5, salvo `FLU_LAST_UPD` e audit. Poi ripristinare il confronto con la riga letta prima del salvataggio.

### Passo D. File che i servizi aprono

1. Allegati flusso: scrivere nella cartella `MASTER_STORAGE_DOCUMENTS`, con root e path uguali a quelli delle righe create dalla console online.
2. Template Excel: scrivere nella cartella `MASTER_STORAGE_EXCEL_TEMPLATE`, con `TEXC_FILE_NAME` nel formato già usato in produzione.
3. La API locale deve poter scrivere su quelle cartelle. Se non può, allegati e template restano sola lettura.
4. Criterio: un template già presente in produzione si apre dalla console locale; un template nuovo, solo su ambiente autorizzato, risulta leggibile dalla console online.

### Passo E. Attivazione, test flag, pianificazione

1. Attivo/disattivo e Test ON/OFF scrivono solo i flag e `FLU_LAST_UPD`, più l’eventuale aggiornamento di `LAST_UPDATE_FLOWS_FRONTEND` deciso al passo C.
2. Non attivare un flusso con Test ON.
3. Pianificazione: salvare `MRC_PIANIFICAZIONI` con la codifica della sezione 5.4 e `FLU_IS_SCHEDULED = 1`. Non scrivere i timestamp di run.
4. Criterio: dopo disattivazione locale, il flusso non compare più tra le elaborazioni nuove dei servizi. Dopo riattivazione, i servizi tornano a elaborarlo. La verifica si fa sul monitor della console online, senza lanciare package dalla console locale. Usare solo un flusso di prova autorizzato.

### Passo F. Test demandati ai servizi

1. Abilitare i pulsanti di test solo se il flusso è disattivo e `FLU_IS_TEST = 1`.
2. Sostituire `RunTestAsync` con il protocollo ricavato nella sezione 4. Il protocollo deve includere: scrittura dello stato di test che i servizi si aspettano, deposito del file nella cartella `TEST_RX` o uso di `TEST_TX`, segnale al servizio, attesa con `COUNT_RETRY_TEST` e `DELAY_RETRY_TEST`, lettura dell’esito prodotto dai servizi, scrittura o rilettura di `MRC_TESTFLUSSO` come fa la console online.
3. Il passo host 140/150/155/160/170/180 deve arrivare al servizio.
4. Test connessione Oracle può restare una apertura della stringa flusso o stabilimento, perché anche la console locale può farlo, ma l’esito va registrato come fa la console online se la scoperta mostra che online scrive `MRC_TESTFLUSSO`.
5. Se il servizio non risponde entro i tentativi, il test è fallito. Non scrivere esito OK.
6. Criterio: lo stesso test, sullo stesso flusso inattivo di prova, lanciato prima dalla console online e poi dalla console locale, produce lo stesso avanzamento di `FLU_TEST_STEP` o lo stesso esito servizio, e sul monitor online compare l’elaborazione del servizio. I package risultano eseguiti dal servizio, non dalla API locale.

### Passo G. Permessi e convivenza

1. La console online resta utilizzabile. Le due console scrivono le stesse tabelle.
2. Un operatore locale continua a poter cambiare solo i destinatari di estrazione, come già fa il filtro di `CatalogEndpoints`.
3. Criterio: una modifica locale è visibile riaprendo lo stesso flusso sulla console online, e viceversa, senza perdita di campi.

---

## 8. Criterio finale di funzionamento

La soluzione 1 è applicata solo se sono veri tutti questi punti:

1. Catalogo locale e catalogo online sono lo stesso database.
2. Aprire la console locale non scrive.
3. Un salvataggio locale a vuoto non cambia il contenuto funzionale della riga.
4. I servizi, senza essere modificati, elaborano un flusso attivato dalla console locale.
5. I servizi non elaborano un flusso disattivato dalla console locale.
6. Un test locale con Test ON e flusso disattivo viene eseguito dai servizi sulle cartelle di test e la console locale mostra l’esito del servizio.
7. Sul monitor della console online, dopo quel test o dopo una elaborazione reale, l’evento di esecuzione procedura host è prodotto dal servizio.
8. Nessun package `EASY_DEM` viene chiamato dalla API locale.
9. Allegati e template creati in locale sono nei percorsi che la console online e i servizi già usano.
10. Le chiavi di `MRC_CONFIGURAZIONI` usate dai servizi non sono state sostituite dal seed locale.

Se anche uno solo di questi punti non è verificato, la console locale non funziona come la console online.

---

## 9. Divieti

- Non implementare la soluzione 2 in questo lavoro: niente worker locale che chiama i package.
- Non chiamare `BOLLE_IN`, `PATOU`, `HUGOBOSS` o altri package dal codice della console.
- Non puntare la console locale a un database diverso da quello dei servizi.
- Non fare test su flussi attivi di produzione.
- Non inviare mail di prova.
- Non stampare secret.
- Non considerare sufficiente aggiornare solo `LAST_UPDATE_FLOWS_FRONTEND`: sulla produzione osservata quella chiave è ferma al 2019 mentre i servizi lavorano.
- Non dichiarare il test riuscito in base al solo controllo locale di canale o di connessione.

---

## 10. Riferimenti nel repository

- Flussi, flow data, test locale, schedule: `src/Dem.Infrastructure.Oracle/Catalog/CatalogFlowProcedures.cs`
- Seed e DDL impliciti: `src/Dem.Infrastructure.Oracle/Catalog/CatalogSeed.cs`
- Configurazioni e seed: `src/Dem.Infrastructure.Oracle/Catalog/ConfigurationProcedures.cs`, `ConfigurationCatalog.cs`
- Mapping colonne: `src/Dem.Infrastructure.Oracle/Data/CatalogModel.cs`, `CatalogEntities.cs`
- Stabilimenti: `src/Dem.Infrastructure.Oracle/Plants/PlantProcedures.cs`, `src/Dem.Infrastructure.Oracle/Data/MrcStabilimento.cs`
- Template Excel: `src/Dem.Infrastructure.Oracle/Catalog/CatalogExcelProcedures.cs`
- Codifica schedule: `src/Dem.Anagrafiche/Catalog/CatalogRules.cs`
- Endpoint: `src/Dem.Api/Endpoints/CatalogEndpoints.cs`
- UI flussi e test: `src/dem-web/components/catalogo/flows-screen.tsx`
- Console online di confronto: `https://mercurio.codetex.com/Source_Code/Pages/ApplicationConfig.aspx`
