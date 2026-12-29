# Guida per agente: integrare "Data flows monitoring" in Mercurio

Analisi del 28/12/2026 sulla console online `https://mercurio.codetex.com/Source_Code/Pages/FlowsMonitoring.aspx` (utente con regole Administrator + LocalAdmin), sulla struttura del suo database (export CSV) e sul codice del repository. Solo lettura: nessun Rework, Upload, Send o Unlock è stato eseguito e nessun codice è stato modificato.

**Scopo:** permettere a un agente di riprodurre la tab nel progetto Mercurio con lo stesso comportamento di oggi.

**Rapporto con gli altri documenti.** `analisi-data-flow-monitoring.md` (21/12) resta valido per il dettaglio di id Ext, larghezze e layout. Dove i due documenti divergono vale questo; le divergenze sono elencate al §14.

**Livello di prova**, indicato accanto alle affermazioni:

- **[V]** verificato: osservato nella pagina, nelle risposte del server o nel CSV.
- **[D]** dedotto: coerente con tutti i dati visti, ma il codice server non è stato letto.
- **[A]** aperto: non noto. Non implementarlo per ipotesi (elenco completo al §12).

---

## 1. Da sapere prima di iniziare

1. **La console online e il progetto locale usano due database diversi. [V]**
   - Online: SQL Server, schema `dbo`, tabelle `TB_*` (tipi `nvarchar`, `bit`, `uniqueidentifier`, `getdate()`, `newsequentialid()` nel CSV).
   - Locale: Oracle, schema `MERCURIO`, tabelle `MRC_*`.
   - Prova sui dati: il flusso 24 ha `LAST_UPD` = 17/05/2024 14:56:56 online, mentre in Oracle il 21/12/2026 risultava 15/12/2026 10:44:43 (`analisi-completamento-soluzione-1.md`, §3).
   - I due documenti "soluzione 1" assumono invece un catalogo unico: quella premessa va corretta.
2. **Le tabelle Oracle del monitoraggio esistono e contengono dati dal 28/12/2026** (§10.1). Prima mancavano gli equivalenti di `TB_TRANSMISSIONS`, `TB_TRANSMISSIONS_DATA`, `TB_LOG_EVENTS`, `TB_LOG_EVENT_TYPES`, `TB_LOG_EVENT_SOURCES`, `TB_LOG_ERROR_CODES`, `TB_HOST_DEM_RXFILE`, `TB_AN_TRANSMISSION_STATUS_CODES`.
3. **Decisione presa: la nuova tab legge da Oracle locale** (§10.1). Oggi contengono i CSV esportati il 28/12; in seguito le aggiornerà una **copia periodica dal SQL Server** (§10.2).
4. **Regole verificate sui dati reali.** Sull'export del 28/12/2026 (15.348 trasmissioni dal 28/11 al 27/12) le regole di perimetro, stato, conteggio e colore di questa guida riproducono la console online: per C001, 1-21 dicembre, 286 celle con le stesse 19 non verdi, e totali settimanali identici (3231 e 3287). Anche il 28/12, con le righe dell'host presenti, coincidono tutte le celle lette online, compreso l'`ErrGiallo` della 1239911.
5. **La tab non elabora nulla.** Legge ciò che scrivono i servizi e, per le azioni manuali, prepara il lavoro che i servizi eseguiranno.

---

## 2. A che cosa serve

È il pannello di controllo dello scambio documenti tra gli stabilimenti Codetex/Coteco e i clienti o fornitori ("attori"). Risponde a queste domande:

- quanti file sono passati, ora per ora, negli ultimi 7 giorni, e se ci sono stati problemi;
- che fine ha fatto un documento preciso (DDT, distinta, bolla);
- perché una trasmissione è fallita: errore di canale, di tracciato o dell'host Oracle;
- che cosa conteneva il file.

Permette inoltre di rilavorare una trasmissione, caricare un file a mano, forzare un invio e sbloccare consegne trattenute.

**Direzioni** (`TB_AN_DELIVERY_TYPES`): `RX` file in ingresso, `TX` file in uscita, `PO` documenti provenienti da altri sistemi, visibili solo in PO view.

### 2.1 Chi produce i dati

```
RX: canale cliente (FTP, SFTP, mail, share)
      -> RX_GATEWAY   scarica il file, crea trasmissione e record file        (EVENT_SOURCE 30)
      -> RX_CORE      legge il tracciato, scrive su DB e su Oracle di
                      stabilimento, esegue le procedure host, sposta il file   (EVENT_SOURCE 40)

TX: tabella host sull'Oracle di stabilimento
      -> TX_CORE      raccoglie la richiesta, crea trasmissione e file         (EVENT_SOURCE 50)
      -> TX_SENDER    invia via FTP, share o mail                              (EVENT_SOURCE 60)

Console web           registra le proprie azioni nel log della trasmissione    (EVENT_SOURCE 10)
```

[V] dai log di trasmissione. La pagina non contiene chiamate dirette ai servizi: l'integrazione visibile passa da database e cartelle. [D]

---

## 3. Come funziona la pagina online

- ASP.NET WebForms + Ext.NET 4.7.1. Ogni azione è un POST alla stessa pagina; il server risponde con uno script che aggiorna griglie, titoli e campi nascosti. [V]
- **Non c'è aggiornamento automatico.** Nessun timer in pagina (la Home invece ne ha uno da 50 s). I dati cambiano solo con un'azione dell'utente. [V]
- Lo stato (nodo selezionato, giorno finale, trasmissione scelta, modalità) vive in campi nascosti rimandati al server a ogni richiesta. [V]
- Tempi osservati: griglia Monitor circa 0,5 s; dettaglio di una cella anche oltre 2 s.

Struttura: a sinistra filtri e albero, al centro la griglia Monitor, a destra quattro riquadri sovrapposti (Transmission, Manual delivery, Flow data, Log transmission).

---

## 4. Da dove arrivano i dati

### 4.1 Tabelle coinvolte

| Tabella | Uso nella tab |
|---|---|
| `TB_TRANSMISSIONS` | Una riga per trasmissione. Fonte di Monitor e Transmission |
| `TB_TRANSMISSIONS_DATA` | Uno o più file per trasmissione. Fonte di Flow data |
| `TB_LOG_EVENTS` | Eventi, collegati con `ID_REF` = `TB_TRANSMISSIONS.ID`. Fonte di Log transmission |
| `TB_LOG_EVENT_TYPES`, `TB_LOG_EVENT_SOURCES`, `TB_LOG_ERROR_CODES` | Descrizioni del log, collegate per `CODE` |
| `TB_HOST_DEM_RXFILE` | Righe RX inviate all'host **nella giornata**, accettate e scartate. Fonte di Log error host e dello stato giallo |
| `TB_AN_FLOWS`, `TB_AN_FLOWS_DATA` | Flusso, tipo documento, flag `ACTIVE` e `IS_TX_MANUAL`, descrizioni |
| `TB_AN_COMPANIES`, `TB_AN_PLANTS`, `TB_AN_ACTORS`, `TB_AN_DOC_TYPES`, `TB_AN_DELIVERY_TYPES` | Albero, combo e descrizioni |
| `TB_AN_SCHEMAS`, `TB_AN_SCHEMA_FIELDS`, `TB_AN_OUTPUTS`, `TB_AN_OUTPUT_FIELDS`, `TB_AN_FLOW_OUTPUTS` | Nomi delle colonne in Preview [D] |
| `TB_CONFIG` | Cartelle radice dei file (`KEY` = valore di `FILE_ROOT`) [D] |
| `TB_USERSRULES`, `TB_RULES`, `TB_USERSPLANTS`, `TB_USERSACTORS`, `TB_USERSPLANTSACTORS`, `TB_USERSFLOWS` | Visibilità per ruolo [A] |
| `TB_AN_TRANSMISSION_STATUS_CODES` | Descrizione dei codici, tentativi (`RETRIES`), codici di test (`TEST`) |

**Il perimetro si ricava dal flusso, non dalla trasmissione. [V]** Azienda, stabilimento, attore e tipo documento vanno letti da `TB_AN_FLOWS`:

- `TB_TRANSMISSIONS.ID_PLANT` è diverso da quello del flusso in 1.942 righe su 15.348: riportano Prato (6, Coteco) mentre il flusso è di PRATO-CDTX (21, Codetex), o viceversa. Con lo stabilimento della riga tornano 5 celle su 20, con quello del flusso 20 su 20.
- `TB_TRANSMISSIONS.ID_ACTOR` è nullo su tutte le RX.
- Solo le PO, che non hanno flusso, usano stabilimento e attore della riga.

Attenzione: `TB_TRANSMISSIONS.ID_FLOW`, `ID_PLANT` e `ID_ACTOR` **non hanno foreign key** nel CSV, e una trasmissione può avere un flusso inesistente (`ID_FLOW = -1`). Usare `LEFT JOIN` verso il flusso. [V]

### 4.2 Transmission: campo a video e colonna DB

| A video | Origine | Prova |
|---|---|---|
| `ID` | `TB_TRANSMISSIONS.ID` | [V] |
| `DATE` (`DATA`) | `DATE_RECEPTION` | [V] confronto con Home |
| `PROCESSED DATE` (`DATA_PROCESSED`) | `DATE_PROCESS`. Avanza a ogni fase, compreso l'invio TX | [V] |
| `DOC KEY` | `DOC_KEY`. Valorizzato solo su TX e PO nel campione | [V] |
| `MASTER_INFO` | `DOC_INFO_MASTER`. Valorizzato solo su RX nel campione | [V] |
| `DELIVERY_TYPE` | `ID_DELIVERY_TYPE` -> `TB_AN_DELIVERY_TYPES.DESCRIPTION` | [D] |
| `ID_FLOW` | `ID_FLOW` | [V] |
| **`EVENT_TYPE`** | **`TB_TRANSMISSIONS.STATUS`**, non la colonna `EVENT_TYPE` | [V] confronto con Home |
| **`STATUS`** (icona) | **Calcolato**, vedi §5 | [V] |
| `COMPANY`, `PLANT`, `ACTOR` | Dal flusso, come `CODE - DESCRIPTION`. Senza flusso (PO), dalla riga | [V] |
| `DOC TYPE` | Descrizione del tipo documento del flusso; vuota se il flusso manca | [V] |

`DATE_SEND` risulta vuoto anche sulle TX inviate: non usarlo. [V]

### 4.3 Flow data

| A video | Origine |
|---|---|
| Titolo del riquadro (`DS_FLOW`) | `TB_AN_FLOWS.DESCRIPTION` |
| `Flow data` (`DS_FLOW_DATA`) | `TB_AN_FLOWS_DATA.DESCRIPTION`, tramite `ID_FLOW_DATA` |
| `File name` | `FILE_NAME` |
| nascosti | `ID` = trasmissione, `ID_DATA` = `TB_TRANSMISSIONS_DATA.ID`, `FILE_NAME_LOCAL`, `FILE_ROOT`, `FILE_PATH` |

**Percorso fisico** [D]: `TB_CONFIG[FILE_ROOT].VALUE` + `FILE_PATH` + `FILE_NAME_LOCAL`.

- `FILE_ROOT` contiene proprio una chiave di configurazione: `MASTER_PROCESSED_FOLDER` o `MASTER_RX_FOLDER`. [V]
- Archivio: `{azienda}\{codice attore}__{ACTGUID}\{stabilimento}\{RX|TX}\{OK|ERR}\{anno}\{mese in lettere, it}`, es. `C002\1132__<guid>\PO\RX\OK\2026\dic`. [V]
- File appena caricato o rilavorato, oppure fallito in lettura: `MASTER_RX_FOLDER` + `READY`. [V]
- Nome locale: `guid___idflusso___nome` (gateway), `nome.___idflusso___guid` (TX), `guid_nome` (Rework). [V]
- `OK`/`ERR` nel percorso **non** coincide con lo stato: esistono trasmissioni `KO` con file in `OK`. [V]

`TB_TRANSMISSIONS_DATA` contiene anche `SOURCE_PASSWORD`, `SOURCE_USERNAME` e `SSHKEY`: non devono mai uscire dall'API.

### 4.4 Log transmission

Righe di `TB_LOG_EVENTS` con `ID_REF` = trasmissione, in ordine di `ID` decrescente. Non per data: nella 1232358 un evento delle 08:38:00 sta sotto uno delle 08:37:58. [V]

| A video | Origine |
|---|---|
| `Time` | `EVENT_DATE` |
| `Description type event` | `TB_LOG_EVENT_TYPES.DESCRIPTION`: `Information`, `Warning`, `Error` |
| `Description event` | `EVENT_DESCRIPTION` |
| `ID`, `ID_REF` | `ID`, `ID_REF` |
| `Source event description` | `TB_LOG_EVENT_SOURCES.DESCRIPTION` |
| `Souce event  detail` (refuso originale) | `EVENT_SOURCE_DETAIL` |
| `User` | `ID_USER`; sempre `0` nel campione, anche sui Rework |
| nascoste | `EVENT_SOURCE`, `EVENT_RESULT_CODE`, `ERROR_CODE`, `ERROR_DESCRIPTION`, `ERROR_TYPE_HOST` |

`ERROR_TYPE_HOST` arriva dalla **testata** (`TB_TRANSMISSIONS`), quindi è uguale su tutte le righe. [V]

Sorgenti: `10` WEB Management Console, `30` RX Gateway, `40` RX Core, `50` TX Core, `60` TX Sender.

### 4.5 Log error host

Legge `TB_HOST_DEM_RXFILE` per `DEM_IDTRANS`, **solo le righe con `DEM_STATUS = -10`**. [V] Gli ID riga visti online coincidono con quelli dell'export; la 1239910 ha 9 righe in tabella, tutte accettate, e la finestra è vuota.

| `DEM_STATUS` | Significato |
|---|---|
| `30` | Accettata dall'host |
| `-10` | Scartata, con il motivo in `DEM_LOG` |
| `NULL` | Non elaborata: visto su due trasmissioni del flusso 281 |

- A video: `Date` (`DEM_DATEINS`), `Text` (`DEM_TEXTFLD`), `Log` (`DEM_LOG`).
- `DEM_TEXTFLD` separa i campi con il carattere di controllo `U+0018`: gestirlo in visualizzazione ed export. [V]
- **La tabella contiene solo la giornata in corso:** le 10.087 righe esportate il 28/12 sono tutte del 28/12 (§5.3). [V]

---

## 5. Logica degli stati

### 5.1 Codici di avanzamento (colonna `EVENT_TYPE`)

`TB_TRANSMISSIONS.STATUS` corrisponde a `TB_AN_TRANSMISSION_STATUS_CODES.STATUS_CODE`, **non** a `ID`. [V] Elenco completo nell'export; questi sono i codici incontrati:

| Codice | Descrizione ufficiale | Righe nel campione | Causa tipica di KO |
|---|---|---|---|
| 90 | RX GATEWAY - Completed | 84, tutte KO | FTP/SFTP non raggiungibile, nessun file |
| 130 | RX CORE - Lettura sorgente | 10, tutte KO | `File has no valid rows !` |
| 140 | RX CORE - Elaborazione dati | 1 KO | `File contains errors.` |
| 170 | RX CORE - Controllo dati HOST | 36, tutte KO | File rifiutato dall'host |
| 180 | RX CORE - Esecuzione procedura HOST | 6, tutte KO | Errore ORA nella procedura |
| 190 | RX CORE - Completed | 5.833, di cui 3 KO | Errore host non recuperato |
| 200 | TX CORE - Pending | 10, tutte KO | `Nessun flusso configurato o flusso non attivo` |
| 225 | TX CORE - ReadingConfiguration | 2 KO | `Nessun flusso configurato !` |
| 250 | TX CORE - Creazione file in corso | 8, tutte KO | Dato non convertibile |
| 330 | SENDER - Invio file in corso | 1 KO | Errore di invio dopo 3 tentativi |
| 390 | SENDER - Completed | 9.318 OK | |
| 1090 | Test Completed | 39 OK | |

Visti online come `Pending`, in transito: 220 (TX CORE - Lettura configurazione) e 290 (TX CORE - Completed).

### 5.2 Icona STATUS

Valori: `OK`, `KO`, `Pending`, `ErrGiallo`. Il segnale di errore è `TB_TRANSMISSIONS.EVENT_TYPE` (0 Information, 1 Warning, 2 Error), **non** `ERROR_TYPE_HOST` o `ERROR_TYPE_DEM`:

```
EVENT_TYPE <> 0                                        -> KO         [V]
STATUS non finale (diverso da 190, 390, 1090)          -> Pending    [V su 220 e 290]
STATUS = 190, con righe in TB_HOST_DEM_RXFILE:
    tutte scartate (-10)                               -> KO         [V]
    almeno una scartata, non tutte                     -> ErrGiallo  [V]
altrimenti                                             -> OK         [V]
```

| ID | Accettate (30) | Scartate (-10) | STATUS online |
|---|---|---|---|
| 1239910 | 9 | 0 | OK |
| 1239911 | 911 | 13 | ErrGiallo |
| 1239909 | 0 | 231 | KO |

Due trasmissioni concluse (1225458, 1235667) hanno `EVENT_TYPE = 0` ma conservano un errore ORA in `ERROR_TYPE_HOST`: sono state recuperate da un tentativo automatico. Con questa regola risultano `OK`. [D: il loro stato online non è stato letto]

### 5.3 Due avvertenze sui dati

- **Lo stato giallo scade.** La trasmissione 1237423 era `ErrGiallo` il 21/12 con 211 righe scartate; il 28/12 risulta `OK` con zero righe in Log error host. La 1239869 (26/12: 231 inserite, 1 accettata) il 28/12 è già `OK`. `TB_HOST_DEM_RXFILE` contiene solo la giornata in corso, quindi lo stato giallo dura **fino allo svuotamento della tabella**, non oltre. Lo stesso vale per i `KO` da scarto totale. Per parità lo stato va ricalcolato a ogni lettura, non memorizzato. [V l'effetto, D che lo svuotamento sia giornaliero]
- **`OK` su TX non garantisce che il file sia partito.** Su 692 TX a 390 lette in Home, 93 avevano come ultimo evento `File ... not sent - 0 bytes` oppure `No attachments - Mail not sent`. [V]

### 5.4 Tentativi automatici

RX Core ritenta da solo gli errori host. Sulla 1239593 si vedono tre nuovi tentativi, gli ultimi due a circa 502 s di distanza, coerenti con `RX_CORE_RETRY_INTERVAL` = 500000 ms. La trasmissione resta la stessa e il log si allunga. [V] È diverso dal Rework manuale (§8.1).

---

## 6. Albero e filtri

### 6.1 Albero

Azienda (`C`) -> Stabilimento (`P`) -> Attore (`A`) -> Tipo documento (`D`). Radice `ALL` nascosta. Nodi tutti espansi al caricamento.

- **Ogni foglia è un flusso.** Con i filtri di default 377 foglie = 377 flussi attivi; con *Flow active only* spento 478 = tutti i flussi non cancellati. La terna stabilimento + attore + tipo documento è unica. [V] Da qui la pagina risale all'`ID_FLOW` per Send e Upload.
- Id nodo: `ID_COMPANY:1`, `ID_PLANT:1`, `ID_ACTOR:{plant}.{actor}`, `ID_DOC_TYPE:{plant}.{actor}.{docType}`. [V]
- Testi: `CODE - DESCRIPTION`; sul tipo documento solo la descrizione. Attori e documenti in ordine alfabetico di descrizione. [V] Per gli stabilimenti l'ordine osservato è compatibile con `ORDER_VIEW` o con la descrizione. [A]

### 6.2 Effetto di ogni filtro

| Controllo | Default | Effetto |
|---|---|---|
| **Flow active only** | ON | Limita ai flussi **oggi** attivi l'albero, **i conteggi Monitor e le righe Transmission**. Stessa settimana su C001: 3231 con ON, 3287 con OFF. Il cambio aggiorna subito solo l'albero; Monitor si aggiorna al successivo click su un nodo [V] |
| **Current day only** | OFF | Limita solo l'albero ai flussi con trasmissioni di oggi. Non cambia i conteggi Monitor [V] |
| **Company / Plant / Actor** | vuoti | Limitano l'albero e le combo a valle. Azzerano la selezione, svuotano le griglie e **riportano la finestra a oggi** (verificato su Company) [V] |
| **Master info** | vuoto | Cerca in `DOC_INFO_MASTER`, sostituisce le righe di Transmission [V] |
| **Doc key** | vuoto | Cerca in `DOC_KEY`, come sopra [V] |
| **Reset All Filter** | | Svuota filtri, selezione e griglie. **Non** cambia la finestra di giorni [V] |
| Collapse / Expand all | | Solo lato browser |

**Regole di ricerca di Master info e Doc key** [V]:

- "contiene", senza distinzione tra maiuscole e minuscole (`2617195` trova `PZT2617195`);
- **nessuna pulizia degli spazi**: con spazi ai lati non trova nulla;
- nessun limite di data;
- **vale solo dentro il nodo selezionato**: lo stesso valore dà 1 riga con C001 selezionata, 0 con C002 e 0 senza selezione;
- applicarne uno svuota l'altro; titolo `Transmission Doc Key <valore>` o `Transmission Master Info <valore>`;
- le trasmissioni PO non si trovano in vista normale.

Non è stata provata la ricerca con campo vuoto: potrebbe restituire l'intero storico. [A]

---

## 7. Monitor e dettaglio

### 7.1 Griglia Monitor

24 righe (ore 00-23) per 7 giorni. L'ultima colonna è il giorno finale (all'apertura, oggi).

- **Cella = numero di trasmissioni con `DATE_RECEPTION` in quel giorno e in quell'ora**, nel nodo selezionato. [V]
- Senza nodo selezionato: tutti zero. Non esiste una vista "tutto": la radice è nascosta. [V]
- **Eccezione: il codice 90 non è contato.** Le trasmissioni 90 compaiono nel dettaglio ma non nel numero né nel colore. Tutte e tre le differenze trovate tra conteggio e righe contengono esattamente una riga 90. [V] Esempio: 17/12 ore 12, cella 59, dettaglio 60.

**Colore** (bordo sinistro), sulle sole righe contate:

| Codice | Regola | Bordo |
|---|---|---|
| `A` | nessuna trasmissione | `#F8F8F8` (anche sfondo) |
| `P` | almeno una `Pending` (prevale su tutto) | `#990000` |
| `O` | tutte `OK` | `#99EB99` |
| `K` | nessuna `OK` | `#FFCCCC` |
| `E` | miste, `OK` insieme a `KO` o `ErrGiallo` | `#EEE000` |

Sfondo `#FDF5E6` per le celle non vuote. [V] **Il giallo della cella non equivale a `ErrGiallo`:** una cella con la sola 1239911 (`ErrGiallo`) è `K`.

**Navigazione:** giorno o settimana avanti/indietro, anche oltre oggi. *Go to day* mette la data scelta come **prima** colonna. *Reload* rilegge senza spostare la finestra. Lo storico risponde almeno fino a marzo 2022; a ottobre 2019 C001 è vuota.

### 7.2 Transmission

Si apre cliccando una cella (numero o icona). Titolo `Transmission gg/mm/aaaa HH:00`. Righe dalla più recente, senza paginazione. Le colonne con filtro testuale lavorano solo nel browser.

Il click su un nodo dell'albero svuota Transmission, Flow data e Log. Il cambio di giorno invece non le tocca.

Selezionare una riga carica Flow data e Log.

### 7.3 Preview, download, export

- **Preview:** finestra con una colonna per campo del tracciato e i valori convertiti (date `2026-07-10 00.00.00`). Online gli spazi arrivano come `&nbsp;`: in locale usare testo normale. [V]
- **Download:** scarica il file originale. Non eseguito.
- **Export Excel** di Transmission, Log e Log error host. Contenuto non verificato. In modalità consegna manuale il pulsante esporta la griglia Transmission normale, non quella visibile: è un difetto online. [V dal codice pagina]
  - Transmission invia al server le righe **già filtrate e nell'ordine a video**. [V] Il formato del file prodotto e il contenuto degli export di Log e Log error host restano non verificati. [A]
  - **In locale (28/12/2026):** le tre griglie si esportano in `.xls` dal browser, come in Contatori, con le righe filtrate e ordinate e le sole colonne visibili.
- **Ordinamento:** clic sull'intestazione, crescente poi decrescente, una colonna per volta; resta attivo aprendo un'altra cella. `STATUS`, `Reworks` e la griglia Monitor non si ordinano. [V] Online date e numeri si ordinano come testo (`ID_FLOW` 145 prima di 92). In locale seguono il valore reale.

---

## 8. Azioni che modificano i dati

Nessuna è stata eseguita. **Con la scelta Oracle non sono realizzabili scrivendo sulle tabelle locali**, perché i servizi leggono il SQL Server (§10.1). Vanno mostrate disabilitate; quando esisterà un canale verso i servizi, tenerle dietro `Console:AllowRealExecution` (oggi `false`).

### 8.1 Reworks

Icona su ogni riga in vista normale. Conferma: titolo `Confirmation request`, testo `Rework the transmission?`.

**Effetto RX** [V], ricostruito dai 44 Rework presenti nell'export:

1. nasce una **nuova trasmissione**, con nuovo ID e nuova data di ricezione, `IS_RETRY = 0` e `RETRIES_DONE = 0` (nelle altre è `NULL`, 1, 2 o 3); l'originale resta invariata;
2. nuovo record con **un solo file**, stesso `FILE_NAME` e stesso MD5 dell'originale (38 casi su 39 confrontabili), copiato in `MASTER_RX_FOLDER\READY` con un nuovo `FILE_NAME_LOCAL`: il GUID iniziale cambia, il resto del nome mantiene la forma dell'originale;
3. nel log della nuova: `EVENT_SOURCE = 10`, `EVENT_SOURCE_DETAIL = 'Console Monitoring Rework'`, `EVENT_DESCRIPTION = 'Rework Started'`, `EVENT_RESULT_CODE = 0`, `ID_USER = 0`, ora senza secondi;
4. RX Core la prende in carico senza passare dal gateway.

È usato soprattutto su trasmissioni già `OK`: 26 originali su 39 lo erano. Non c'è quindi un blocco sullo stato. In 30 giorni **nessun Rework su TX**.

Aperti [A]: codice iniziale di `STATUS` ed effetto su TX. L'utente che rilavora **non è tracciato**.

### 8.2 Upload file (RX)

Pulsante a destra di Transmission. Controlli, nell'ordine [V]:

1. nessuna riga selezionata e nodo diverso da `D` -> `Warning` / `No items selected!`;
2. flusso non RX -> `Error` / `Flow delivery type must be Rx`;
3. altrimenti si apre la finestra `Upload file on {stab}-{descr}; {codice attore} {descr}; {tipo documento}`. Il file è obbligatorio.

Il flusso viene dalla riga selezionata oppure dalla foglia. Attesa massima 45 s, messaggio di errore `Error during uploading`.

Effetto probabile [D]: come il Rework, senza l'evento "Rework Started". Nell'export 7 RX non hanno eventi né del gateway né di Rework, e tutte hanno un file `guid_nome`: sono con ogni probabilità caricamenti manuali. Limiti su dimensione ed estensione non noti. [A]

### 8.3 Send document Code (TX)

Attivo solo su una foglia. Chiede un codice documento obbligatorio, poi `Start send`. Titolo `Send  ({id} id flow) - {percorso}`.

- Il tooltip ne dichiara l'effetto: `Manual Create TX transmission, write document code to Host table`. Scrive quindi nella tabella host dell'Oracle di stabilimento; TX Core la raccoglie e crea la trasmissione. [D]
- **Difetto online:** su una foglia RX la finestra si apre lo stesso, con id vuoto (`Send  ( id flow)`). [V] Il comportamento di `Start send` in quel caso è ignoto. In locale bloccarlo.
- Nome della tabella host, colonne scritte e controlli sul codice: non noti. [A]

### 8.4 Management manual Delivery

Mostra le TX trattenute in attesa di sblocco, per flussi con `IS_TX_MANUAL = 1`. Oggi l'unico è il 133, attivo. [V]

Attivandola: Transmission e Log nascosti, griglia manuale visibile con caselle di selezione, PO view disabilitato. *Unlock Manual Delivery* invia le righe selezionate.

Nei periodi controllati non c'era alcuna riga, e nell'export il flusso 133 non ha trasmissioni. Lo stato di blocco è probabilmente il codice **285, `TX CORE - Parcheggio file`** ("Trasmissione parking file"). [D] La scrittura di sblocco e l'anteprima restano ignote. [A]

---

## 9. PO view

Commuta la pagina sulle trasmissioni `PO`. [V]

- Albero fino all'attore, senza tipi documento. Selezione e filtri azzerati.
- Nascosti: Master info, Doc key, Management Delivery, Flow data e le colonne `Reworks`, `ID_FLOW`, `DOC TYPE`. Send disabilitato.
- Il pulsante diventa `RX/TX view`; il secondo click ripristina.
- Vista poco usata: nelle settimane campionate, solo due trasmissioni (febbraio e marzo 2025). Una è la 850329: `ID_FLOW = -1`, attore vuoto, codice 200, `KO`.

---

## 10. Integrazione nel progetto Mercurio

### 10.1 Fonte dei dati: Oracle locale (deciso dall'utente il 28/12/2026)

La tab legge **solo** dallo schema Oracle `MERCURIO`. Le tabelle sono state create dall'utente il 28/12/2026 con [proposta-tabelle-monitoraggio-oracle.sql](proposta-tabelle-monitoraggio-oracle.sql).

**Contenuto attuale:** 156.433 righe caricate dai CSV, con conteggi identici ai file e verifica del §13 superata.

- Trasmissioni dal 28/11/2026 al 28/12/2026, ore 11:54.
- **File e log solo fino al 27/12:** le 168 trasmissioni del 28/12 hanno i riquadri Flow data e Log vuoti.
- Righe host: solo quelle del 28/12.
- I dati sono fermi a quel momento: `SINC_LAST_OK` = 28/12/2026 11:55.

| Origine SQL Server | Oracle | Prefisso | Contenuto |
|---|---|---|---|
| `TB_TRANSMISSIONS` | `MRC_TRASMISSIONI` | `TRS_` | Trasmissioni |
| `TB_TRANSMISSIONS_DATA` | `MRC_DATITRASMISSIONE` | `DTRS_` | File, senza credenziali del canale |
| `TB_LOG_EVENTS` | `MRC_LOGEVENTI` | `LGEV_` | Eventi |
| `TB_HOST_DEM_RXFILE` | `MRC_SCARTIHOST` | `SCHO_` | Righe host della giornata, accettate e scartate |
| `TB_LOG_EVENT_TYPES` | `MRC_TIPIEVENTO` | `TPEV_` | Decodifica |
| `TB_LOG_EVENT_SOURCES` | `MRC_SORGENTIEVENTO` | `SREV_` | Decodifica |
| `TB_LOG_ERROR_CODES` | `MRC_CODICIERRORE` | `CDER_` | Decodifica |
| `TB_AN_TRANSMISSION_STATUS_CODES` | `MRC_CODICISTATOTRASMISSIONE` | `CDST_` | Decodifica |
| `TB_AN_COMPANIES` | `MRC_MONCOMPAGNIE` | `MCMP_` | Catalogo dedicato |
| `TB_AN_PLANTS` | `MRC_MONSTABILIMENTI` | `MSTB_` | Catalogo dedicato |
| `TB_AN_ACTORS` | `MRC_MONATTORI` | `MATT_` | Catalogo dedicato |
| `TB_AN_DOC_TYPES` | `MRC_MONTIPIDOCUMENTO` | `MTDO_` | Catalogo dedicato |
| `TB_AN_FLOWS` | `MRC_MONFLUSSI` | `MFLU_` | Catalogo dedicato |
| `TB_AN_FLOWS_DATA` | `MRC_MONDATIFLUSSO` | `MDFL_` | Catalogo dedicato |
| nessuna | `MRC_SINCRONIZZAZIONI` | `SINC_` | Stato della copia |

**Le `MRC_MON*` sono una copia di sola lettura del catalogo online, con gli stessi ID.** La tab non deve mai usare al loro posto `MRC_FLUSSI`, `MRC_ATTORI` e simili, che contengono righe diverse (§10.2). Fuori dal monitoraggio nessuno le usa e nessuna schermata le modifica. Restano quelle esistenti solo utenti, regole, `MRC_TIPICONSEGNA` e `MRC_CONFIGURAZIONI`.

**Due conseguenze della scelta:**

1. **Creare le tabelle non basta: qualcuno deve riempirle.** I servizi scrivono sul SQL Server, quindi senza la copia del §10.2 la tab resta vuota.
2. **Rework, Upload, Send e Unlock non possono funzionare scrivendo su Oracle.** I servizi non leggono queste tabelle: una riga inserita lì non verrebbe mai elaborata. Restano disabilitate finché non si decide come raggiungere i servizi.

### 10.2 Alimentazione: copia periodica dal SQL Server (deciso dall'utente il 28/12/2026)

Un processo separato dall'API legge il SQL Server online con un'utenza di sola lettura e scrive nelle nuove tabelle `MRC_*`. Servizi e console online non cambiano.

```
SQL Server online (sola SELECT) -> Dem.Monitoring.Sync -> Oracle MERCURIO, tabelle §10.1 -> API -> tab
```

#### Parametri

Valori proposti, **da confermare con l'utente**:

| Parametro | Proposta | Motivo |
|---|---|---|
| Intervallo | 5 minuti | I servizi online lavorano già a cicli di circa 1-2 minuti |
| Storico iniziale | 12 mesi | Circa 220.000 trasmissioni e 1,4 milioni di eventi, stimati dagli ID (18.000 trasmissioni al mese tra marzo 2025 e dicembre 2026) |
| Finestra riletta a ogni giro | 7 giorni | Coincide con il Monitor; il ritardo massimo visto tra ricezione ed elaborazione è 23 minuti |

Lo storico limita anche le ricerche *Doc key* e *Master info*: online trovano documenti più vecchi, in locale no.

#### Prerequisiti

1. **Utenza SQL Server di sola lettura**, creata dal DBA. Proposta, mai eseguita:

```sql
-- SQL Server. Sostituire mercurio_lettura con l'utente creato dal DBA.
GRANT SELECT ON dbo.TB_TRANSMISSIONS                TO mercurio_lettura;
GRANT SELECT ON dbo.TB_LOG_EVENTS                   TO mercurio_lettura;
GRANT SELECT ON dbo.TB_LOG_EVENT_TYPES              TO mercurio_lettura;
GRANT SELECT ON dbo.TB_LOG_EVENT_SOURCES            TO mercurio_lettura;
GRANT SELECT ON dbo.TB_LOG_ERROR_CODES              TO mercurio_lettura;
GRANT SELECT ON dbo.TB_AN_TRANSMISSION_STATUS_CODES TO mercurio_lettura;
GRANT SELECT ON dbo.TB_HOST_DEM_RXFILE              TO mercurio_lettura;
-- Per colonna: restano escluse credenziali e stringhe di connessione
GRANT SELECT ON dbo.TB_TRANSMISSIONS_DATA (ID, ID_TRANS, ID_FLOW_DATA, ID_TRANSFER_TYPE, SOURCE_NAME, SOURCE_PATH,
      FILE_ROOT, FILE_PATH, FILE_NAME_LOCAL, FILE_NAME, FILE_SIZE, MD5, MAIL_TO, MAIL_CCN, MAIL_BCN,
      MAIL_SUBJECT, MAIL_BODY, LAST_UPD) TO mercurio_lettura;
GRANT SELECT ON dbo.TB_AN_FLOWS (ID, GUID, DESCRIPTION, ID_COMPANY, ID_PLANT, ID_ACTOR, ID_DOC_TYPE,
      ID_DELIVERY_TYPE, IS_TX_MANUAL, ACTIVE, DELETED) TO mercurio_lettura;
GRANT SELECT ON dbo.TB_AN_FLOWS_DATA (ID, ID_FLOW, PROGR, DESCRIPTION, ACTIVE, DELETED) TO mercurio_lettura;
GRANT SELECT ON dbo.TB_AN_COMPANIES (ID, CODE, DESCRIPTION, ACTIVE, DELETED) TO mercurio_lettura;
GRANT SELECT ON dbo.TB_AN_PLANTS (ID, CODE, DESCRIPTION, ID_COMPANY, ACTIVE, DELETED) TO mercurio_lettura;
GRANT SELECT ON dbo.TB_AN_ACTORS (ID, ACTGUID, CODE, ID_COMPANY, DESCRIPTION, ACTIVE, DELETED) TO mercurio_lettura;
GRANT SELECT ON dbo.TB_AN_DOC_TYPES (ID, CODE, DESCRIPTION, ACTIVE, DELETED) TO mercurio_lettura;
```

2. **Rete:** la macchina che esegue la copia deve raggiungere sia il SQL Server sia Oracle, ed essere sempre accesa. Da indicare.
3. **Script Oracle** approvato ed eseguito.
4. **Catalogo dedicato** caricato prima delle trasmissioni (sotto).

#### Confronto degli ID: eseguito il 28/12/2026, non superato

Le trasmissioni puntano a flussi, stabilimenti e attori con gli ID del SQL Server. Il catalogo Oracle è una copia di quello online ferma a circa il flusso 587: da allora i due sono cresciuti separatamente, e le prove fatte in locale hanno occupato ID che online sono di altri.

| Oggetto | Assenti in Oracle | Stesso ID, contenuto diverso |
|---|---|---|
| Flussi | 29 (tra 590 e 619, tranne 608), di cui 12 attivi | 588, 589, 608: online due flussi BALENCIAGA e un import difetti, in Oracle flussi di prova |
| Flow data | 53 (da 903 in poi, tranne 920) | 900, 901, 902, 920 |
| Attori | 305 | 304: online CHRISTIAN DIOR, in Oracle "Attore di Test" |
| Tipi documento | 55-61 | 54 |
| Aziende, stabilimenti | nessuno | nessuno, ma Oracle ha righe di prova in più (aziende 6 e 26, stabilimenti 22 e 42) che possono coincidere con ID futuri online |

Altre differenze:

- **`ACTIVE`:** 17 flussi sono attivi in Oracle e inattivi online (114, 122, 124, 204, 212, 228, 269, 270, 313, 316, 318, 336, 340, 341, 342, 402, 403). *Flow active only* darebbe risultati diversi.
- **Codici:** in Oracle 23 codici doppi hanno un suffisso con l'ID (`PO#21`, `13129#133`). Online non c'è.
- I GUID di tutti gli altri flussi e attori coincidono. `RAWTOHEX` mostra i primi tre gruppi con i byte invertiti rispetto a SQL Server.

**Caricare le trasmissioni sul catalogo attuale darebbe risultati sbagliati** per 167 trasmissioni su 15.516 (1,1%): alcune sparirebbero, altre comparirebbero sotto un flusso o un cliente non loro.

**Deciso dall'utente il 28/12/2026: opzione A, catalogo dedicato.**

| Opzione | Come funziona | Valutazione |
|---|---|---|
| **A. Catalogo di sola lettura per il monitoraggio** (scelta) | La copia porta in Oracle anche aziende, stabilimenti, attori, tipi documento, flussi e flow data online, in tabelle dedicate. La tab usa solo quelle | Parità garantita e automatica, nessun conflitto futuro, catalogo locale intatto. Sei tabelle piccole in più |
| B. Riallineare il catalogo `MRC_*` | Sostituire le righe di prova, inserire le mancanti, correggere `ACTIVE` | Serve l'export completo di flussi, schemi e output. Si perdono le righe di prova, e il problema si ripresenta alla prima modifica da una delle due parti |

Il riallineamento completo di `MRC_*` servirà solo se Oracle sostituirà il SQL Server, a ridosso del passaggio.

#### Un giro di copia

Le letture partono sempre da un ID, così usano la chiave primaria e non scandiscono le tabelle di produzione.

1. Bloccare la riga `MONITORAGGIO` di `MRC_SINCRONIZZAZIONI` (`FOR UPDATE NOWAIT`) per tutta la durata, su una connessione dedicata. Se è occupata, saltare il giro.
2. **Decodifiche e catalogo:** copiare per intero le quattro decodifiche e le sei `MRC_MON*`, in quest'ordine: aziende, stabilimenti, attori, tipi documento, flussi, flow data. Aggiornare solo le righe cambiate. Convertire i GUID in .NET (`Guid.ToByteArray()`), non come testo.
3. **Trasmissioni:** da `@idDa` in poi, aggiornando le esistenti e inserendo le nuove. `@idDa` è il primo valore disponibile tra:
   - il più piccolo `TRS_ID` con ricezione negli ultimi 7 giorni;
   - il massimo `TRS_ID` copiato + 1, se in Oracle non c'è nulla di così recente (ripresa dopo un fermo);
   - il primo ID online dentro lo storico richiesto, se la tabella è vuota.
4. **Trasmissioni vecchie non concluse:** rileggere per ID quelle con `TRS_STATUS` diverso da 190, 390 e 1090 ricevute negli ultimi 90 giorni. Serve per le consegne manuali sbloccate tardi.
5. **File:** tutti quelli delle trasmissioni rilette, più i nuovi. Cambiano cartella dopo la creazione. Fermarsi all'ultima trasmissione copiata al passo 3, altrimenti la foreign key fallisce; il resto arriva al giro dopo.
6. **Eventi:** solo inserimento, da `massimo LGEV_ID - 1000`. Il margine recupera gli eventi confermati online in ordine diverso dall'ID.
7. **Righe host:** (`MRC_SCARTIHOST`, accettate e scartate) allineare l'intera tabella, **cancellazioni comprese**, in un'unica transazione. Senza cancellazioni le trasmissioni resterebbero `ErrGiallo` o `KO` anche quando online tornano `OK` (§5.3). Cancellare solo dopo aver letto l'origine fino in fondo e senza errori.
8. Scrivere `SINC_LAST_OK`, **sulla stessa connessione che tiene il blocco** (un'altra resterebbe in attesa), e confermare. In caso di errore scrivere `SINC_LAST_ERROR` e lasciare invariato `SINC_LAST_OK`.

Letture online (per blocchi da 5.000 righe, proseguendo dall'ultimo ID letto):

```sql
-- SQL Server
SELECT TOP (5000) ID, ID_DELIVERY_TYPE, ID_FLOW, DATE_RECEPTION, DATE_PROCESS, DATE_SEND, ID_PLANT, ID_TRANS_HOST,
       DOC_KEY, STATUS, ERROR_TYPE_DEM, ERROR_TYPE_HOST, EVENT_TYPE, EVENT_ID_KEY, IS_TEST, TEST_STEP, IS_RETRY,
       RETRIES_DONE, IS_SCHEDULED, ID_MAILMESSAGE, DOC_INFO_MASTER, ID_ACTOR
FROM dbo.TB_TRANSMISSIONS WHERE ID >= @idDa ORDER BY ID;

SELECT TOP (5000) ID, ID_TRANS, ID_FLOW_DATA, ID_TRANSFER_TYPE, SOURCE_NAME, SOURCE_PATH, FILE_ROOT, FILE_PATH,
       FILE_NAME_LOCAL, FILE_NAME, FILE_SIZE, MD5, MAIL_TO, MAIL_CCN, MAIL_BCN, MAIL_SUBJECT, MAIL_BODY, LAST_UPD
FROM dbo.TB_TRANSMISSIONS_DATA WHERE ID >= @idDa AND ID_TRANS <= @ultimaTrasmissione ORDER BY ID;

SELECT TOP (5000) ID, ID_REF, EVENT_TYPE, EVENT_SOURCE, EVENT_SOURCE_DETAIL, EVENT_DESCRIPTION, EVENT_DATA,
       EVENT_RESULT_CODE, EVENT_DATE, ERROR_CODE, ID_USER
FROM dbo.TB_LOG_EVENTS WHERE ID >= @idDa ORDER BY ID;

SELECT DEM_IDROW, DEM_IDTRANS, DEM_IDFLOW, DEM_DATEINS, DEM_TEXTFLD, DEM_TEXTFLD1, DEM_TEXTFLD2, DEM_STATUS, DEM_LOG
FROM dbo.TB_HOST_DEM_RXFILE ORDER BY DEM_IDROW;
```

#### Regole

- **Mai scrivere sul SQL Server.** Nessuna chiamata ai package Oracle né ai servizi. In Oracle si scrivono solo le tabelle del §10.1 e `MRC_SINCRONIZZAZIONI`.
- **Ripetibile:** `MERGE` per ID, una transazione per blocco. Un'interruzione non lascia duplicati e il giro successivo riprende da dove si era fermato.
- **Primo carico:** stesso codice, dal più vecchio al più recente. Con lo storico a 12 mesi per i file e gli eventi il punto di partenza è il primo ID relativo al periodo: trovarlo una volta sola, fuori dagli orari di punta.
- **Carico leggero:** una sola connessione al SQL Server, letture brevi, timeout di 30 secondi.
- **Testi troppo lunghi:** oltre 4000 byte Oracle rifiuta la riga. Troncare e scrivere un avviso nel log con tabella e ID.
- **Date:** copiarle così come sono, senza conversioni di fuso orario.
- **Credenziali:** stringhe di connessione solo nei user secrets o nelle variabili d'ambiente. Mai nei log.
- **Spento finché non è autorizzato:** `MonitoringSync:Enabled = false` come valore predefinito, separato da `Console:AllowRealExecution`.

#### Collocazione

| Voce | Proposta |
|---|---|
| Progetto | `src/Dem.Monitoring.Sync`, worker .NET `net10.0`, aggiunto a `Dem.slnx` |
| Pacchetti | `Microsoft.Data.SqlClient` per la lettura; `Oracle.ManagedDataAccess.Core`, già in uso, per la scrittura |
| Configurazione | Sezione `MonitoringSync`: `Enabled`, `SourceConnectionString`, `IntervalMinutes`, `HistoryMonths`, `WindowDays` |
| Test | Scelta di `@idDa`, ripresa dopo interruzione, allineamento degli scarti, troncamento |

La tab mostra **"Dati aggiornati al ..."** con `SINC_LAST_OK` e un avviso se l'ultima copia riuscita ha più di tre intervalli. Online questa informazione non c'è; in locale serve, perché i dati non sono in tempo reale.

#### Verifica della copia

Confrontare gli ultimi 7 giorni completi. I totali devono coincidere:

```sql
-- SQL Server
SELECT CAST(DATE_RECEPTION AS date) AS GIORNO, STATUS, COUNT(*) AS N
FROM dbo.TB_TRANSMISSIONS
WHERE DATE_RECEPTION >= DATEADD(day, -7, CAST(GETDATE() AS date)) AND DATE_RECEPTION < CAST(GETDATE() AS date)
GROUP BY CAST(DATE_RECEPTION AS date), STATUS ORDER BY 1, 2;
```

```sql
-- Oracle
SELECT TRUNC(CAST(TRS_DATE_RECEPTION AS DATE)) AS GIORNO, TRS_STATUS, COUNT(*) AS N
FROM MRC_TRASMISSIONI
WHERE TRS_DATE_RECEPTION >= TRUNC(SYSDATE) - 7 AND TRS_DATE_RECEPTION < TRUNC(SYSDATE)
GROUP BY TRUNC(CAST(TRS_DATE_RECEPTION AS DATE)), TRS_STATUS ORDER BY 1, 2;
```

Verificare anche una trasmissione oggi gialla online: il numero di righe in *Log error host* deve essere uguale a quello copiato. Se `TB_HOST_DEM_RXFILE` non contiene quelle righe, la fonte è un'altra (§12, punto 2) e la copia degli scarti va riprogettata.

### 10.3 Recuperare la logica originale

Chi ha accesso al SQL Server può chiudere gran parte dei punti aperti con queste letture:

```sql
SELECT o.type_desc, o.name, m.definition
FROM sys.sql_modules m
JOIN sys.objects o ON o.object_id = m.object_id
WHERE m.definition LIKE '%TB_TRANSMISSIONS%'
   OR m.definition LIKE '%TB_HOST_DEM_RXFILE%'
ORDER BY o.type_desc, o.name;

SELECT * FROM TB_AN_TRANSMISSION_STATUS_CODES ORDER BY ID;
SELECT * FROM TB_LOG_EVENT_TYPES;
SELECT * FROM TB_LOG_EVENT_SOURCES;
SELECT * FROM TB_LOG_ERROR_CODES;
SELECT * FROM TB_RULES;
```

Se la prima non restituisce nulla, la logica è nel codice della console online: chiedere il sorgente di `FlowsMonitoring.aspx.cs`. Se le definizioni trovate contraddicono questa guida, valgono le definizioni.

### 10.4 Query Oracle di riferimento

Eseguite su Oracle il 28/12/2026, con risultati uguali alla console online. `:da` = giorno finale - 6, `:a` = giorno finale + 1.

```sql
-- Trasmissioni del perimetro, vista normale. Azienda, stabilimento e attore vengono dal flusso (§4.1)
SELECT t.TRS_ID, t.TRS_DATE_RECEPTION, t.TRS_DATE_PROCESS, t.TRS_DOC_KEY, t.TRS_DOC_INFO_MASTER,
       t.TRS_ID_FLOW, t.TRS_STATUS, t.TRS_EVENT_TYPE, tc.TCON_DESCRIPTION,
       c.MCMP_CODE, c.MCMP_DESCRIPTION, p.MSTB_CODE, p.MSTB_DESCRIPTION,
       a.MATT_CODE, a.MATT_DESCRIPTION, d.MTDO_DESCRIPTION,
       NVL(h.RIGHE_HOST, 0) AS RIGHE_HOST, NVL(h.SCARTATE, 0) AS SCARTATE
FROM MRC_TRASMISSIONI t
JOIN MRC_MONFLUSSI f           ON f.MFLU_ID = t.TRS_ID_FLOW AND f.MFLU_DELETED = 0
JOIN MRC_MONSTABILIMENTI p     ON p.MSTB_ID = f.MFLU_ID_PLANT
JOIN MRC_MONCOMPAGNIE c        ON c.MCMP_ID = f.MFLU_ID_COMPANY
JOIN MRC_MONATTORI a           ON a.MATT_ID = f.MFLU_ID_ACTOR
JOIN MRC_MONTIPIDOCUMENTO d    ON d.MTDO_ID = f.MFLU_ID_DOC_TYPE
LEFT JOIN MRC_TIPICONSEGNA tc  ON tc.TCON_ID = t.TRS_ID_DELIVERY_TYPE
LEFT JOIN (SELECT SCHO_IDTRANS, COUNT(*) AS RIGHE_HOST,
                  SUM(CASE WHEN SCHO_STATUS = -10 THEN 1 ELSE 0 END) AS SCARTATE
           FROM MRC_SCARTIHOST GROUP BY SCHO_IDTRANS) h ON h.SCHO_IDTRANS = t.TRS_ID
WHERE t.TRS_DATE_RECEPTION >= :da AND t.TRS_DATE_RECEPTION < :a
  AND t.TRS_ID_DELIVERY_TYPE IN (1, 2)
  AND f.MFLU_ID_COMPANY = :azienda
  AND (:stabilimento IS NULL OR f.MFLU_ID_PLANT = :stabilimento)
  AND (:attore IS NULL OR f.MFLU_ID_ACTOR = :attore)
  AND (:tipoDocumento IS NULL OR f.MFLU_ID_DOC_TYPE = :tipoDocumento)
  AND (:soloAttivi = 0 OR f.MFLU_ACTIVE = 1)
ORDER BY t.TRS_DATE_RECEPTION DESC, t.TRS_ID DESC;

-- Log della trasmissione: ordine per ID decrescente, non per data
SELECT e.LGEV_ID, e.LGEV_EVENT_DATE, tp.TPEV_DESCRIPTION, e.LGEV_EVENT_DESCRIPTION, e.LGEV_ID_REF,
       e.LGEV_EVENT_SOURCE, so.SREV_DESCRIPTION, e.LGEV_EVENT_SOURCE_DETAIL,
       e.LGEV_EVENT_RESULT_CODE, e.LGEV_ERROR_CODE, er.CDER_DESCRIPTION,
       t.TRS_ERROR_TYPE_HOST, e.LGEV_ID_USER
FROM MRC_LOGEVENTI e
JOIN MRC_TRASMISSIONI t         ON t.TRS_ID = e.LGEV_ID_REF
LEFT JOIN MRC_TIPIEVENTO tp     ON tp.TPEV_CODE = e.LGEV_EVENT_TYPE
LEFT JOIN MRC_SORGENTIEVENTO so ON so.SREV_CODE = e.LGEV_EVENT_SOURCE
LEFT JOIN MRC_CODICIERRORE er   ON er.CDER_CODE = e.LGEV_ERROR_CODE
WHERE e.LGEV_ID_REF = :id
ORDER BY e.LGEV_ID DESC;

-- File della trasmissione
SELECT x.DTRS_ID, x.DTRS_ID_TRANS, y.MDFL_DESCRIPTION, x.DTRS_FILE_NAME,
       x.DTRS_FILE_NAME_LOCAL, x.DTRS_FILE_ROOT, x.DTRS_FILE_PATH
FROM MRC_DATITRASMISSIONE x
LEFT JOIN MRC_MONDATIFLUSSO y ON y.MDFL_ID = x.DTRS_ID_FLOW_DATA
WHERE x.DTRS_ID_TRANS = :id
ORDER BY x.DTRS_ID;
```

- **Tempi:** circa 0,5 s per una settimana di C001, con `FetchSize` di 4 MB sul lettore. Contare le righe host con una sola aggregazione, come sopra: con due sottoquery per riga servivano 3 s.
- **Monitor:** leggere le righe della settimana con la prima query, scartare il codice 90, calcolare lo stato e raggruppare per giorno e ora in C#. Una settimana di C001 conta circa 3.300 righe: lo stesso codice serve così griglia e dettaglio, senza regole duplicate.
- **Cella:** intervallo di un'ora, codice 90 incluso.
- **Doc key / Master info:** stesso perimetro, senza date. In Oracle il confronto distingue le maiuscole, online no: usare `INSTR(UPPER(t.TRS_DOC_KEY), UPPER(:valore)) > 0`. Non togliere gli spazi e rifiutare il valore vuoto.
- **Stringhe vuote:** Oracle le tratta come `NULL`. Considerare "nessun errore host" i valori `NULL` e `'0'`.
- **Stato:** applicare la regola del §5.2 con `TRS_EVENT_TYPE`, `TRS_STATUS`, `SCARTATE` e `RIGHE_HOST`. Tutte scartate significa `SCARTATE = RIGHE_HOST`.
- **PO view:** query a parte, con `TRS_ID_DELIVERY_TYPE = 3`, senza join sul flusso: stabilimento e attore dalla riga (`TRS_ID_PLANT`, `TRS_ID_ACTOR`, quest'ultimo spesso nullo), azienda dallo stabilimento, nessun filtro sui flussi attivi.

### 10.5 Collocazione nel codice

Seguire la struttura esistente:

| Strato | Riferimento attuale | Aggiunta proposta |
|---|---|---|
| Menu | `src/dem-web/components/shell/app-chrome.tsx` | Voce di primo livello, come online (non sotto Configurazione) |
| Pagina | `src/dem-web/app/configurazione/log/page.tsx` | `src/dem-web/app/monitoraggio/page.tsx` |
| Schermata | `src/dem-web/components/catalogo/` | `src/dem-web/components/monitoraggio/` |
| Chiamate | `src/dem-web/lib/api.ts`, `use-resource.ts` | Riutilizzare; tipi dedicati in `lib/` |
| Endpoint | `src/Dem.Api/Endpoints/LogEndpoints.cs` | `MonitoringEndpoints.cs`, registrato in `Program.cs` |
| Logica | `src/Dem.Anagrafiche/Catalog/` | Regole pure di stato e colore, con test unitari |
| Dati | `src/Dem.Infrastructure.Oracle/Data/` | Entità per le tabelle del §10.1 in `MercurioDbContext`, sola lettura |
| Script | `src/Dem.Infrastructure.Oracle/Data/*.sql` | `mercurio-monitoraggio.sql`, dalla proposta in `docs/` dopo l'approvazione |
| Copia dati | nessuno | `src/Dem.Monitoring.Sync`, processo separato dall'API (§10.2) |
| Ruoli | `src/Dem.Api/Auth/FlowAccess.cs` | Estendere: oggi gestisce solo Operator |

Prima di scrivere codice Next.js leggere `src/dem-web/AGENTS.md`.

### 10.6 API proposta

| Metodo e percorso (`/api/monitoring`) | Parametri |
|---|---|
| `GET /tree` | `activeOnly`, `todayOnly`, `companyId`, `plantId`, `actorId`, `view` |
| `GET /grid` | perimetro, `lastDay`, `activeOnly`, `view` |
| `GET /status` | ora dell'ultima copia riuscita |
| `GET /transmissions` | perimetro, `day` + `hour` oppure `docKey` oppure `masterInfo` |
| `GET /transmissions/{id}` | file e log |
| `GET /transmissions/{id}/host-errors` | |
| `GET /transmissions/{id}/files/{dataId}/preview` e `/download` | |
| `POST /transmissions/{id}/rework` | fase 4 |
| `POST /flows/{id}/upload`, `POST /flows/{id}/send` | fase 4 |
| `POST /manual-deliveries/unlock` | fase 4 |

Il perimetro (`companyId`, `plantId`, `actorId`, `docTypeId`) è obbligatorio almeno a livello di azienda.

### 10.7 Fasi

1. **Basi (completata il 28/12/2026):** esecuzione dello script, caricamento dei CSV e verifica (§13). La copia automatica (§10.2) si può sviluppare dopo la tab.
2. **Consultazione:** albero, filtri, Monitor, Transmission, Flow data, Log, Log error host, PO view.
3. **File:** Preview, Download, export. Serve l'accesso alle cartelle UNC indicate nella configurazione.
4. **Azioni:** Rework, Upload, Send, Unlock. Solo dopo aver definito il canale verso i servizi e chiuso i punti del §12, dietro `AllowRealExecution` e con autorizzazione esplicita.

---

## 11. Controlli e sicurezza

- **Ruoli.** [V] Osservati online il 28/12/2026 con OperatorTest1, CustomerTest1 e un Administrator, e applicati in locale:

  | | Administrator | LocalAdmin | Operator | Customer |
  |---|---|---|---|---|
  | Menu | tutto | tutto, senza utenti e regole [D] | Home, monitoraggio | Home, monitoraggio |
  | Dati del monitoraggio | tutti | tutti [D] | stabilimenti + attori + flussi assegnati, **sommati** | solo le coppie stabilimento/attore |
  | Filtri Company, Plant, Reset | sì | sì [D] | nascosti | nascosti |
  | Reworks | sì | sì [D] | sì | colonna nascosta |
  | Upload, Send, consegne manuali, Preview, Download | sì | sì [D] | sì | sì |

  Nessun utente online ha il solo LocalAdmin: la sua colonna viene dalla descrizione della regola ("Vede tutto compete al LocalAdmin"; per Administrator "comprese le anagrafiche di gestione utenti e ruoli").
  Le PO non hanno flusso: per Operator si usano stabilimento e attore della riga, per Customer la coppia. [D] In un mese ce n'è una sola, quindi il caso non è stato verificato.
- **Applicare il perimetro nel server su ogni chiamata**, compresi dettaglio, file e download per ID. Nascondere i nodi dell'albero non basta.
- **Percorsi file:** costruirli solo da valori letti nel DB, verificando che restino sotto la radice configurata.
- Non restituire password, chiavi SSH, stringhe di connessione o percorsi UNC.
- Trattare come testo i contenuti di log, preview e host, mai come HTML.

### 11.1 Difetti online: replicare o correggere

L'obiettivo è la parità. Questi casi sono però difetti evidenti: proporre la correzione e **chiedere conferma all'utente**.

| Comportamento online | Proposta |
|---|---|
| Con *Current day only* l'albero ripete le foglie, una per trasmissione (98 foglie per 27 flussi) | Una foglia per flusso |
| Il codice 90 manca dal conteggio: cella e dettaglio non coincidono | Mantenere, con indicazione a video |
| Send si apre anche su flussi RX | Bloccare |
| Export della griglia sbagliata in consegna manuale | Esportare quella visibile |
| Rework senza utente | Registrare l'utente |
| Dopo Reset le combo Plant/Actor restano ridotte (visto il 21/12) | Ricaricare le liste |
| Colonna `EVENT_TYPE` che mostra lo stato di avanzamento | Mantenere il nome, aggiungere la descrizione |

---

## 12. Punti aperti

Se uno di questi serve per il passo in corso, fermarsi e chiedere.

1. Stato online delle trasmissioni recuperate da un tentativo automatico (§5.2).
2. ~~Origine di Log error host~~: chiuso, è `TB_HOST_DEM_RXFILE` (§4.5). Resta da sapere a che ora viene svuotata.
3. Motivo dell'esclusione del codice 90 e presenza di altri codici esclusi.
4. ~~Filtri per Operator e Customer; permessi sulle singole azioni~~: chiuso (§11). Resta da verificare il perimetro delle PO.
5. Rework: stato iniziale e comportamento su TX.
6. Send: tabella host, colonne e validazioni.
7. Consegna manuale: conferma del codice 285 e scrittura di sblocco.
8. Upload: limiti sul file e sequenza delle scritture.
9. Preview: lettura dal file o dal DB; comportamento con file mancante o illeggibile.
10. ~~Trasmissioni di test~~: chiuso. Non sono escluse; spariscono con *Flow active only* perché i loro flussi sono inattivi.
11. Ricerca con campo vuoto ed eventuale numero massimo di righe.
12. Contenuto dei file Excel esportati.
13. ~~Permessi con ID locali e online diversi~~: chiuso. Attori e flussi assegnati si abbinano al catalogo online per GUID, gli stabilimenti per ID e codice; ciò che non si abbina (per esempio "Attore di Test") non dà accesso.
14. Copia dal SQL Server: conferma di intervallo e storico, macchina che la esegue, utenza di sola lettura (§10.2).
15. ~~Join dei codici di stato~~: chiuso, `TRS_STATUS` = `CDST_STATUS_CODE` (§5.1).

---

## 13. Verifiche di accettazione

Confrontare la tab locale con quella online, stesso utente, subito dopo una copia riuscita. I dati sono vivi: rileggere sempre il valore online. Le prove su date passate richiedono che lo storico copiato le comprenda.

| # | Prova | Atteso |
|---|---|---|
| 1 | Apertura | Oggi ultima colonna, Active ON, Current day OFF, tutto a zero, Send disabilitato |
| 2 | Active ON e OFF | Foglie = flussi attivi, poi tutti i non cancellati |
| 3 | C001, 17/12/2026 ore 12, Active ON | Cella 59 `E`, dettaglio 60 righe; la 1235636 (codice 90) solo nel dettaglio |
| 4 | C001, 11/12/2026 ore 04 | 1 trasmissione, `K` |
| 5 | Doc key `2617195`, C001 | 1226464 `OK` e 1222806 `KO` (più eventuali successive) |
| 6 | Stessa ricerca con C002 o senza nodo | 0 righe |
| 7 | Master info `2916/b`, C001 | 1235640 `KO`, codice 190 |
| 8 | Dettaglio 1226464 | 1 file `EQ50-00990.csv`, 5 eventi, primo da TX Sender |
| 9 | Dettaglio 1232359 | Evento `Rework Started`, sorgente 10 |
| 10 | PO view, C001, 06/03/2025 ore 11 | 850329 `KO`, attore vuoto |
| 11 | Trasmissione di oggi con scarti parziali | `ErrGiallo`, righe in Log error host, cella `E` o `K` secondo §7.1 |
| 12 | Go to day 22/12/2026 | Finestra 22-28/12 |
| 13 | Upload su foglia TX | `Flow delivery type must be Rx` |
| 14 | Combo Company con finestra spostata | La finestra torna a oggi |
| 15 | Utente Operator | Stesso perimetro della console online, anche chiamando l'API per ID |

**Prova automatica consigliata.** Con i dati dell'export caricati, C001 e Active ON, dal 1 al 21/12/2026 devono risultare non verdi **solo** queste 19 celle (giorno e ora di ricezione), su 286 non vuote:

| Colore | Celle |
|---|---|
| `E` | 01/12 16 e 18 e 20; 02/12 12 e 13; 03/12 15 e 16; 04/12 12 e 15; 11/12 12; 12/12 08; 16/12 10 e 16; 17/12 09, 12 e 15; 21/12 09 e 15 |
| `K` | 11/12 04 |

Totale della settimana 1-7/12: 3231 con Active ON, 3287 con OFF. Il risultato presuppone il catalogo dedicato caricato con i valori del 28/12.

---

## 14. Correzioni rispetto all'analisi del 21/12

| Tema | Prima | Ora |
|---|---|---|
| Database | Catalogo unico (documenti "soluzione 1") | Due database distinti (§1) |
| Flow active only | Filtra solo l'albero | Filtra anche Monitor e Transmission (§6.2) |
| Master info / Doc key | Indipendenti dal perimetro | Limitati al nodo selezionato (§6.2) |
| `EVENT_TYPE` | Codice dell'ultimo evento | `TB_TRANSMISSIONS.STATUS` (§4.2) |
| Colore `E` | "Errore giallo / attenzione" | Esiti misti (§7.1) |
| `ErrGiallo` | Solo descritto | Scarto parziale dell'host, temporaneo (§5) |
| Upload su TX | La finestra non si apre | Messaggio `Flow delivery type must be Rx` (§8.2) |
| Rework | Effetto ignoto | Crea una nuova trasmissione, caso RX (§8.1) |
| Ordine del log | Dal più recente | Per `ID` decrescente (§4.4) |
| PO view | Nasconde alcune colonne | Nasconde anche Master info, Doc key e Management Delivery (§9) |
