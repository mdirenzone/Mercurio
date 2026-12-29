# Analisi per agente: tab Data Flow Monitoring

Contratto di lettura della pagina live `Data flows monitoring` della DEM Management Console.

Questo file descrive schermate, stati, eventi, campi, comandi e regole osservati il 21/12/2026 su `https://mercurio.codetex.com/`. Va letto per intero prima di replicare, interrogare o confrontare la tab. Non inventare comportamenti non scritti qui. Non inserire password, stringhe di connessione o segreti.

La console locale del repository Mercurio, alla data dell’analisi, non contiene questa tab. La navigazione locale di configurazione elenca Flussi, Output, Schemi, Template Excel, Contatori, Configurazioni globali, Log, Opzioni. Il Log locale è il file di log applicativo, non il pannello `Log transmission`.

---

## 0. Istruzioni operative per l’agente

1. Trattare questa pagina come sola lettura, salvo richiesta esplicita dell’utente di eseguire una scrittura.
2. Azioni vietate senza autorizzazione esplicita: Reworks, Unlock Manual Delivery, Upload, Start send, conferma di qualunque `Ext.Msg` di scrittura, salvataggi, eliminazioni.
3. Azioni di sola lettura ammesse: login, apertura pagina, selezione albero, click cella Monitor, selezione riga Transmission, Preview, apertura/chiusura Log error host, filtri, navigazione date, Reload, Reset All Filter, apertura e chiusura delle finestre Upload/Send senza confermare, toggle PO view, toggle Management manual Delivery e ritorno alla vista normale.
4. Ogni DirectRequest è asincrono. Non leggere store, titoli o hidden field subito dopo il click. Attendere maschera `loading...` / `Loading...` spenta e poi il valore atteso (titolo, conteggio store, hidden field).
5. I conteggi Monitor e le righe Transmission sono dati live. Un secondo click sulla stessa cella può cambiare il numero. Non usare i numeri di esempio come costanti.
6. Dopo un’analisi, lasciare la pagina in stato neutro: finestre chiuse, PO view spento, Management Delivery spento, nessuna selezione obbligatoria.
7. Non chiamare i package Oracle dalla console. I servizi `RX_GATEWAY`, `RX_CORE`, `TX_CORE`, `TX_SENDER` restano gli unici esecutori.

---

## 1. Identità della pagina

| Voce | Valore osservato |
|---|---|
| Portale | `COTECO: Web application portal, DEM Management Console  ( Ver. 0.1.0 )` |
| Voce di menu | `Data flows monitoring` |
| URL | `https://mercurio.codetex.com/Source_Code/Pages/FlowsMonitoring.aspx` |
| Stack | ASP.NET + Ext.NET 4.7.1 + Ext JS, tema Gray, locale Ext `it` |
| Etichette UI | inglese, con alcuni testi italiani (`Tutti gli stabilimenti`, `Riduci`, messaggio Send) |
| Utente di sessione visibile | `Welcome mdirenzone` |
| Accesso | da `Login.aspx`, poi toolbar `MainContent_cmdFlowsMonitoring` oppure URL diretto se la sessione è valida |

Toolbar principale, id Ext:

- `MainContent_cmdHome` → `Home.aspx`
- `MainContent_cmdConfig` splitbutton, menu: Flows, Outputs, Schemas, Document type, Excel template, Companies, Actors, Plants, Counter, ActorPlants, Release notes
- `MainContent_cmdFlowsMonitoring` → questa pagina
- `MainContent_cmdLogout`
- `MainContent_cmdManual` → DirectRequest `isUpload:true` (download del manuale)

Viewport: `MainContent_ViewportMain`, layout border.

---

## 2. Layout

Tre regioni.

### 2.1 West — `TreePanelFolders`

- Titolo: `Company/Plant/Actor`
- Regione `west`, larghezza 300, collassabile (`Riduci`)
- `rootVisible: false`. Il nodo radice interno ha testo `Tutti gli stabilimenti`, `TYPE=ALL`, icona `icon-world`
- Margine superiore 105 per lasciare spazio ai filtri docked

Docked, dall’alto:

1. Checkbox `Current day only` — `MainContent_cbxGetTreePanlNow` — default **OFF**
2. Checkbox `Flow active only` — `MainContent_cbxFlowActiveOnly` — default **ON** (`value:true`)
3. Collapse all `MainContent_btnCollapseAll` tooltip `Collapse all rows` → `App.TreePanelFolders.collapseAll()`
4. Expand all `MainContent_btnExpandAll` tooltip `Expand all rows` → `App.TreePanelFolders.expandAll()`
5. `Reset All Filter` — `MainContent_btnResetFilter` tooltip `Reset all filter`
6. Combo `Company` — `MainContent_cmbFilterCompany` — `forceSelection`, `queryMode:local`, `anyMatch`, `typeAhead`
7. Combo `Plant` — `MainContent_cmbFilterPlant`
8. Combo `Actor` — `MainContent_cmbFilterActor`
9. Testo `Master info` — `MainContent_txtMasterInfo` + pulsante `MainContent_btnFilterMasterInfo` tooltip `Filter by Master Info`
10. Testo `Doc key` — `MainContent_txtDocKey` + pulsante `MainContent_btnFilterDocKey` tooltip `Filter by Doc Key`
11. `Send document Code` — `MainContent_btnSend` — default **disabled**. Tooltip: `Manual Create TX transmission, write document code to Host table`
12. `PO view` — `MainContent_btnMonitorView` tooltip `Change view`. Hidden flag `MainContent_cbxViewMod`
13. `Management manual Delivery` — `MainContent_btnManagementDelivery` tooltip `Filter and view Manual Delivery locked Flows only`. Hidden flag `MainContent_cbxManagementDelivery`

### 2.2 Center — Monitor

Pannello `MainContent_PanelMonitoringFlows`, regione `center`, larghezza 450, splitter.

Griglia `MainContent_GridPanelMonitoringFlows`:

- Titolo iniziale `Monitor`, icona calendario. Dopo il click di un nodo albero il titolo diventa `Monitor  - ` più il percorso selezionato, con spazi doppi intorno al trattino. Esempi: `Monitor  - C001 - CODETEX `, `Monitor  - C001 - CODETEX /PZ - Ponzone `, `Monitor  - C001 - CODETEX /AZ - Andezeno /3985 - AGNONA SRL /BEM `.
- Selezione cella: `MainContent_CellSelectionModelItems`, `selType: cellmodel`
- `sortableColumns: false`
- 24 righe fisse, una per ora `00:00` … `23:00`
- Hidden field `MainContent_DayHidden` formato `ddMMyyyy`. Al 21/12/2026 valore iniziale `21122026`

Toolbar Monitor:

| Controllo | Id | Tooltip / effetto |
|---|---|---|
| Last week | `MainContent_btnWeekLast` | `Go to the previous seven days` |
| Last day | `MainContent_btnDayLast` | `Go to the previous one day` |
| Next day | `MainContent_btnDayNext` | `Go the next day` |
| Next week | `MainContent_btnWeekNext` | `Go to the seven days later` |
| Go to day | `MainContent_dtfDayToGo` formato `d/m/Y` + `MainContent_btnGoToDay` tooltip `Go to day select` |
| Reload | `MainContent_btnReload` tooltip `Reload grid` |
| TEST | `MainContent_btnTEST` | hidden e disabled |

### 2.3 East — dettaglio

Form `MainContent_FormPanelDetail`, regione `east`, margine `105 5 5 0`, flex 1.

Pannello `MainContent_PanelDetail` contiene, dall’alto:

1. `GridPanelTransmission` titolo iniziale `Transmission`
2. `GridPanelTransmissionManual` titolo `Manual delivery transmissions`, **hidden** in vista normale
3. `GridPanelTransmissionData` titolo vuoto oppure nome flusso
4. `GridPanelLog` titolo `Log transmission`

Toolbar verticali a destra delle griglie Transmission / Log.

---

## 3. Stato nascosto da leggere sempre

Leggere questi campi Ext dopo ogni DirectRequest. Non fidarsi solo del testo visibile.

| Id | Ruolo | Valori osservati |
|---|---|---|
| `MainContent_TYPE_HIDDEN` | livello albero selezionato | `""` nessuna selezione, `C` company, `P` plant, `A` actor, `D` doc type |
| `MainContent_ID_COMPANY_HIDDEN` | company | es. `1` = C001 |
| `MainContent_ID_PLANT_HIDDEN` | plant | es. `1` Andezeno, `4` Ponzone |
| `MainContent_ID_ACTOR_HIDDEN` | actor | es. `208`, `297` |
| `MainContent_ID_DOC_TYPE_HIDDEN` | doc type | es. `9` = BEM |
| `MainContent_DATE_HIDDEN` | giorno della cella Monitor | es. `2026-12-21` |
| `MainContent_HOUR_HIDDEN` | ora della cella Monitor | es. `9` |
| `MainContent_DayHidden` | ultimo giorno della finestra Monitor | `ddMMyyyy`, es. `21122026` |
| `MainContent_ID_LOG_HIDDEN` | ID trasmissione selezionata | es. `1237657` |
| `MainContent_ID_FLOW_SELECT_HIDDEN` | ID_FLOW per upload | default `-1` |
| `MainContent_ID_TRAN_LOG_ERROR_HOST` | ID per Log error host | default `-1` |
| `MainContent_cbxViewMod` | PO view | `false` vista RX/TX normale, `true` PO view |
| `MainContent_cbxManagementDelivery` | Management Delivery | `false` / `true` |
| `FormatType` | export | iniziale vuoto; diventa `xls` dopo export |
| `MainContent_HIDDEN_TYPE` | hidden di pagina | osservato vuoto |

---

## 4. Albero Company / Plant / Actor / Doc type

### 4.1 Gerarchia e TYPE

| TYPE | Significato | Leaf | Id nodo osservato | Campi record |
|---|---|---|---|---|
| `ALL` | radice interna | no | `CORPORATE` | tutti gli id vuoti |
| `C` | company | no | `ID_COMPANY:1` | `ID_COMPANY` |
| `P` | plant | no | `ID_PLANT:1` | `ID_COMPANY`, `ID_PLANT` |
| `A` | actor | no in vista normale; in PO view resta `leaf:false` ma senza figli e non espandibile | `ID_ACTOR:1.208` | + `ID_ACTOR` |
| `D` | document type | sì | `ID_DOC_TYPE:1.208.9` | + `ID_DOC_TYPE`, icona `icon-pagelandscape` |

Testi osservati:

- Company: `C001 - CODETEX`, `C002 - COTECO`
- Plant: `AZ - Andezeno`, `PZ - Ponzone`, `DW - DATAWAREHOUSE`, …
- Actor: `3985 - AGNONA SRL`, `297 - HUGO BOSS AG.`, `3336 - ASPESI`, …
- Doc type: `BEM`, `DDT BOLLE IN USCITA`, `BOLLE IN INGRESSO`, `DISTINTA`, `DDT MAGAZZINO`, `PRELIEVI_IN`, …

Al load del 21/12/2026, filtri default, albero completo:

- C: 2, P: 8, A: 147, D: 374
- nodi espansi
- nessuna selezione (`TYPE_HIDDEN` vuoto)

### 4.2 Click nodo

Evento `itemclick`, buffer 200 ms, maschera `Loading...` su `MainContent_PanelMonitoringFlows`.

ExtraParams: `TEXT`, `TYPE`, `ID_COMPANY`, `ID_PLANT`, `ID_ACTOR`, `ID_DOC_TYPE`.

Effetto:

- aggiorna gli hidden di selezione
- ricarica Monitor per il perimetro scelto
- aggiorna il titolo Monitor con il percorso del nodo
- riporta il titolo Transmission a `Transmission` e svuota la griglia finché non si clicca una cella
- `Send document Code` resta disabled se `TYPE != D`
- `Send document Code` diventa enabled solo con `TYPE = D`

Senza selezione: Monitor tutto `0` / `STA_n = A`, Transmission vuota.

Con `C001` selezionata: Monitor settimana corrente con conteggi live. Esempio 21/12/2026 dopo selezione C001: 87 celle non zero.

Selezione osservata di foglia `BEM` (`ID_DOC_TYPE=9`, actor 208, plant 1): `TYPE_HIDDEN=D`, Send enabled. Titolo finestra Send: `Send  (134 id flow) - C001 - CODETEX /AZ - Andezeno /3985 - AGNONA SRL /BEM`.

---

## 5. Filtri west

Ogni filtro lancia DirectRequest. Attendere fine maschera.

### 5.1 Current day only

- Default OFF
- Change → DirectRequest `action:'Change'`
- ON osservato: albero ridotto a A 39 / D 263. C e P restano 2 e 8. I conteggi D sono live: in una lettura precedente della stessa data D era 236
- Monitor resta a 7 giorni. Non collassa la griglia a un solo giorno
- Transmission non viene azzerata dal solo toggle
- OFF ripristina A 147 / D 374

### 5.2 Flow active only

- Default ON
- OFF osservato: A 165 / D 471
- ON ripristina A 147 / D 374
- Filtra l’albero. Non è un filtro della griglia Transmission

### 5.3 Combo Company / Plant / Actor

Select → DirectRequest con `CMB` = `COMPANY` | `PLANT` | `ACTOR`, maschera su `TreePanelFolders`.

Store combo: `field1` = id, `field2` = testo.

Valori company: `1` `C001 - CODETEX`, `2` `C002 - COTECO`.

Plant iniziali (10): `AZ - Andezeno` `1`, `AR - Arezzo` `7`, `DW - DATAWAREHOUSE` `19`, `PZ - Ponzone` `4`, `PO - Prato` `6`, `PO - PRATO-CDTX` `21`, `RE - Reggio Emilia` `3`, `LM - Unità Co.Te.Co srl presso Lamintess` `11`, `CG - Unità Co.Te.Co. srl presso Cangioli` `9`, `TC - Unità Co.Te.Co. srl presso Tessil Club Lanificio srl` `16`.

Il combo Plant e l’albero non coincidono. Con filtri default l’albero mostra 8 plant: AZ, DW, PZ, PRATO-CDTX, RE, AR, PO Prato, CG. LM e TC restano nel combo e non compaiono nell’albero, anche con `Flow active only` OFF. Dopo il filtro Company `C001` il combo Plant passa a 6 voci e include `PK - Unità Codetex srl presso Cris Conf Confezioni` id `5`, assente sia dal combo iniziale sia dall’albero.

Actor iniziali: 170 voci. Stesso testo può avere `field1` diversi, es. `13669 - ATELIER STIMAMIGLIO SRL` id 258 e 259; `0 - ATTORE DI DEFAULT` id 227 e 231.

Osservato:

- Company `C001`: albero solo C001, P 5, A 112, D 283, plant combo 6, actor combo resta 170. Titolo Transmission torna `Transmission`, 0 righe. `TYPE_HIDDEN` diventa vuoto. I conteggi Monitor tornano tutti a 0 / `STA_n = A`. Il titolo Monitor può restare quello della selezione precedente, es. `Monitor  - C001 - CODETEX `
- Poi Plant `PZ - Ponzone`: P 1, A 45, D 110, actor combo 49
- Poi Actor: albero ridotto a quell’actor e ai suoi doc type

I combo filtrano l’albero. Non selezionano da soli un nodo. Dopo il filtro Company osservato, Monitor non resta sui conteggi del perimetro precedente: va riletto solo dopo un nuovo click su un nodo.

### 5.4 Master info

Pulsante freccia, extraParams `TYPE=MASTER_INFO`, maschera sull’intero viewport.

Osservato con valore `28505`, C001 ancora selezionata:

- titolo Transmission: `Transmission Master Info 28505`
- 1 riga: RX OK, ID 1237495, MASTER `28505`, FLOW 540, actor `1035 - VITALE BARBERIS`, doc `BOLLE IN INGRESSO`
- albero e Monitor **non** cambiano
- il campo `Doc key` viene svuotato

### 5.5 Doc key

Pulsante freccia, extraParams `TYPE=DOC_KEY`.

Osservato con `PZT2618737`:

- titolo: `Transmission Doc Key PZT2618737`
- 1 riga TX: ID 1237657, ID_FLOW 494, EVENT_TYPE 390, STATUS OK, DOC TYPE `DDT MAGAZZINO`, actor `297 - HUGO BOSS AG.`, plant `PZ - Ponzone`
- albero e Monitor restano sul perimetro C001
- il campo `Master info` viene svuotato
- la stessa trasmissione, in un click precedente della stessa sessione, era stata vista Pending; al momento del filtro Doc key era già OK. I dati live cambiano

Master info e Doc key sono filtri alternativi della sola griglia Transmission: applicare uno svuota il campo dell’altro.

### 5.6 Reset All Filter

DirectRequest con maschera sul viewport.

Osservato dopo filtri combo + Master info:

- albero torna C 2 / P 8 / A 147 / D 374
- combo Company/Plant/Actor svuotate
- Master info e Doc key svuotati
- Current day OFF, Flow active ON
- `TYPE_HIDDEN` vuoto
- Monitor tutto zero
- Transmission titolo `Transmission`, 0 righe
- Send disabled
- DayHidden resta `21122026`
- **anomalia osservata:** dopo Reset, plant combo restava a 6 voci e actor combo a 49, cioè gli store ridotti dai filtri precedenti. Un reload completo della pagina (`FlowsMonitoring.aspx`) riporta plant 10 e actor 170

---

## 6. Griglia Monitor

### 6.1 Modello riga

Campi: `HOUR`, `V_HOUR`, `STA_1`…`STA_7`, `DAY_1`…`DAY_7`, `ID`.

- `HOUR`: 0…23
- `V_HOUR`: `00:00`…`23:00`
- `DAY_n`: conteggio trasmissioni in quell’ora e giorno
- `STA_n`: stato aggregato della cella

Colonne visibili: `Hours` (`V_HOUR`) + 7 giorni. Colonna `HOUR` hidden, dataIndex `HOUR`.

Intestazioni giorno formato `dd - mm - yyyy`. Finestra default al 21/12/2026: `15 - 12 - 2026` … `21 - 12 - 2026`. `DAY_1` è il giorno più vecchio, `DAY_7` è `DayHidden`.

### 6.2 Colori `colorRenderer`

Il renderer usa `STA_` + indice colonna visibile. La colonna hidden `HOUR` non entra in `metadata.columnIndex`. `DAY_1` legge `STA_1`. Verificato sul DOM.

| STA | Significato osservato | Sfondo | Bordo sinistro 5px |
|---|---|---|---|
| `A` | nessuno / vuoto | `#F8F8F8` | `#F8F8F8` |
| `O` | OK | `#FDF5E6` | `#99EB99` verde |
| `K` | KO | `#FDF5E6` | `#ffcccc` rosa |
| `E` | errore giallo / attenzione | `#FDF5E6` | `#eee000` giallo |
| `P` | Pending | `#FDF5E6` | `#990000` rosso scuro |

Nella settimana 15–21/12/2026 su C001 gli STA osservati erano A/O/E/P. `P` è comparso sulla cella `12:00` / `21 - 12 - 2026`, valore 32, bordo `#990000`; in quella cella c’erano righe TX `Pending` con `EVENT_TYPE=220`. `K` è stato visto nella settimana 08–14/12/2026, cella `04:00` / `11 - 12 - 2026`, valore 1, bordo `#ffcccc`: unica riga RX `KO`, `EVENT_TYPE=170`, ID 1231405.

Una cella `E` non implica che tutte le righe Transmission siano in errore. Esempio: `09:00` del 21/12/2026, STA `E`, conteggio 36, di cui 35 OK e 1 KO.

Ogni cella giorno ha command `detail`, icona tabella. Il command e il `cellclick` aprono entrambi le Transmission di quell’ora/giorno.

### 6.3 Apertura dettaglio ora/giorno

Due strade equivalenti sul risultato:

1. `cellclick` → `cmdDaySelect(panel, htmlTD, cellIndex, record, …)` → `CompanyX.cmdDaySelect(HOUR, V_HOUR, DAY)`
2. command `detail` → DirectRequest sulla colonna, maschera su `GridPanelTransmission`

Mapping `cellIndex` → `DAY` offset rispetto a `DayHidden` (la colonna hidden `HOUR` conta):

| cellIndex | colonna | DAY offset | command DAY |
|---|---|---|---|
| 2 | DAY_1 | 6 | 6 |
| 3 | DAY_2 | 5 | 5 |
| 4 | DAY_3 | 4 | 4 (nessun case, resta cellIndex) |
| 5 | DAY_4 | 3 | 3 |
| 6 | DAY_5 | 2 | 2 |
| 7 | DAY_6 | 1 | 1 |
| 8 | DAY_7 | 0 | 0 |

`DAY=0` = giorno di `DayHidden`. `DAY=6` = primo giorno della finestra.

DirectMethod: `CompanyX.cmdDaySelect(HOUR, V_HOUR, DAY)`.

Dopo il click osservato su `09:00` / 21/12/2026:

- titolo Transmission: `Transmission 21/12/2026 09:00`
- `DATE_HIDDEN=2026-12-21`
- `HOUR_HIDDEN=9`
- 36 righe

Click su Hours (`V_HOUR`) non è il percorso di dettaglio.

### 6.4 Navigazione date

`DayHidden` è sempre l’ultimo giorno visibile, colonna destra.

| Azione | Effetto osservato |
|---|---|
| Last day | finestra 14–20/12, DayHidden `20122026` |
| Next day | da 20/12 torna 15–21/12, DayHidden `21122026` |
| Next day da oggi 21/12 | ammesso: finestra 16–22/12, DayHidden `22122026` |
| Last week | 08–14/12, DayHidden `14122026` |
| Next week | da 08–14 torna 15–21/12 |
| Go to day `18/12/2026` | la data scelta diventa **prima** colonna: 18–24/12, DayHidden `24122026`. Le colonne possono cadere oltre oggi |
| Go to day `15/12/2026` | riporta 15–21/12 |
| Reload | ricarica Monitor sulla finestra corrente |

La navigazione date **non** azzera un filtro Master info / Doc key già applicato. Osservato: dopo Last day / Last week / Go to day / Reload il titolo restava `Transmission Master Info 28505` con 1 riga.

Reload non cambia DayHidden né il titolo Transmission.

---

## 7. Griglia Transmission

Id: `GridPanelTransmission`. Plugin: `gridfilters`, selectionmemory, selectionsubmit, bufferedrenderer.

Selezione riga: `MainContent_RowSelectionModel`. Select → DirectRequest `ID=getItemSelected(App.GridPanelTransmission)`, maschera su `MainContent_PanelDetail`. Carica Flow data + Log e scrive `MainContent_ID_LOG_HIDDEN`.

### 7.1 Colonne vista normale

| Header | dataIndex | Note |
|---|---|---|
| STATUS | command | icone, non testo |
| Reworks | command `reworks` | tooltip `reworks file`. **Scrittura** |
| PROCESSED DATE | `DATA_PROCESSED` | renderer `blackDate`, format `d/m/Y H:i:s` |
| DOC KEY | `DOC_KEY` | filtro stringa |
| MASTER_INFO | `DOC_INFO_MASTER` | filtro stringa |
| DELIVERY_TYPE | `DELIVERY_TYPE` | `RX` o `TX`, filtro stringa |
| DATE | `DATA` | renderer `blackDate`, format `d/m/Y H:i:s` |
| ID | `ID` | id trasmissione |
| ID_FLOW | `ID_FLOW` | filtro stringa |
| EVENT_TYPE | `EVENT_TYPE` | codice numerico dell’ultimo evento, non sinonimo di STATUS |
| COMPANY | `DS_COMPANY` | |
| PLANT | `DS_PLANT` | filtro stringa |
| ACTOR | `DS_ACTOR` | filtro stringa |
| DOC TYPE | `DS_DOC_TYPE` | filtro stringa |

`blackDate`: se valore `01/01/0001 00:00:00` mostra stringa vuota.

### 7.2 STATUS e `cmdSetStatus`

Command icone, `prepareCommand: cmdSetStatus`. Una sola icona visibile:

| STATUS | command visibile | icona |
|---|---|---|
| `OK` | `TranAccept` | Accept |
| `KO` | `TranDecline` | Decline |
| `Pending` | `TranPending` | Error |
| `ErrGiallo` | `TranErrGiallo` | ErrorDelete |

Le icone STATUS non hanno DirectEvent di comando. Sono indicatori.

### 7.3 STATUS e EVENT_TYPE

Le icone Transmission dipendono da `STATUS` (`OK`, `KO`, `Pending`, `ErrGiallo`). `EVENT_TYPE` è il codice dell’ultimo evento e non determina da solo lo STATUS.

| EVENT_TYPE | Contesto osservato |
|---|---|
| `190` | RX. Visto su STATUS `OK`, `KO` e `ErrGiallo`. Non significa da solo “RX completata OK” |
| `140` | RX KO, es. 1237480 |
| `170` | RX KO, es. 1231405 e altre bolle/prelievi |
| `180` | RX KO, es. 1234450 |
| `90` | RX KO, es. 1235636 |
| `220` | TX Pending |
| `390` | TX con STATUS `OK` |

Home usa gli stessi codici nel campo `STATUS` della griglia last transmissions. Lì `STATUS` è numerico come `EVENT_TYPE`, non il testo `OK`/`KO` della tab Monitoring.

### 7.4 Reworks — vietato in analisi

Click command → conferma:

- title: `Confirmation request`
- message: `Rework the transmission?`

Solo dopo Yes parte DirectRequest con `ID` riga, maschera su `GridPanelTransmission`. Non confermare.

### 7.5 Toolbar destra Transmission

- `MainContent_btnExportXlsPanelDetail` → `exportData('xls')` → `FormatType=xls` + `GridPanelTransmission.store.submitData`
- `MainContent_btnUploadFile` tooltip `Upload file (RX)`

Regola Upload, client `before`:

```
if (getItemSelected(App.GridPanelTransmission) == '' && App.MainContent_TYPE_HIDDEN.value != 'D') {
  Ext.Msg.alert('Warning','No items selected!');
  return false;
}
```

Osservato:

- nessuna selezione, TYPE vuoto → alert `Warning` / `No items selected!`, finestra chiusa
- TYPE `D`, nessuna riga Transmission → finestra non aperta
- riga RX selezionata (ID 1237496, FLOW 542, IMPORT DIFETTI, actor 1035, plant PZ) → finestra aperta, titolo `Upload file on PZ-Ponzone; 1035 VITALE BARBERIS; IMPORT DIFETTI`, `ID_FLOW_SELECT_HIDDEN=542`
- riga TX selezionata → finestra **non** aperta

Upload è RX. Non premere `Upload`.

### 7.6 Titoli Transmission

| Condizione | Titolo osservato |
|---|---|
| iniziale / reset / selezione albero senza cella | `Transmission` |
| cella Monitor | `Transmission dd/mm/yyyy HH:00` |
| filtro Doc key | `Transmission Doc Key <valore>` |
| filtro Master info | `Transmission Master Info <valore>` |

---

## 8. Griglia Flow data

Id: `GridPanelTransmissionData`. Compare sotto Transmission. In PO view è hidden.

Titolo = `DS_FLOW` della trasmissione selezionata. Esempi:

- `HUGOBOSS MS-TX SPEDITO UPWARE EQ50`
- `GIUNTINI - IMPORT BOLLE`

Una trasmissione può avere più file: osservate 3 righe sulla TX 1237494, ID_FLOW 498.

Se si seleziona una trasmissione senza file, il titolo può restare quello precedente e lo store va a 0 righe. Verificare sempre lo store, non solo il titolo.

### 8.1 Campi

`ID`, `ID_DATA`, `DS_FLOW`, `DS_FLOW_DATA`, `FILE_NAME`, `FILE_NAME_LOCAL`, `FILE_ROOT`, `FILE_PATH`.

Colonne visibili: `Flow data` (`DS_FLOW_DATA`), `File name`, `Preview`, `Download`.

### 8.2 Esempi file

TX 1237657 OK:

- `DS_FLOW_DATA`: `HB MS- TX SPEDITO`
- `FILE_NAME`: `EQ50-01102.csv`
- `FILE_NAME_LOCAL`: `EQ50-01102.csv.___494___a3dfb531-1e6c-4a47-ab09-c125e90b9c50`
- `FILE_ROOT`: `MASTER_PROCESSED_FOLDER`
- `FILE_PATH`: `C001\297__2fa4c0fe-6752-4d41-9fac-d14890fcc906\PZ\TX\OK\2026\dic`

RX KO 1237480:

- `DS_FLOW_DATA`: `GIUNTINI DW- RX BOLLA IMPORT`
- `FILE_NAME`: `GIUNTIBT2384_2612210931.TXT`
- `FILE_PATH`: `C001\13129__525f6234-404a-4d54-9342-e5edb3d77d34\DW\RX\ERR\2026\dic`
- in questo caso la cartella è `ERR`

La cartella `ERR` non è una regola generale di STATUS KO o ErrGiallo. RX KO 1237664 e RX ErrGiallo 1237423 avevano `FILE_PATH` in `...\RX\OK\2026\dic`.

TX Pending vista in sessione: 0 file, titolo Flow data stale.

### 8.3 Preview

Command `preview`, tooltip `preview file`. DirectRequest `ID` + `ID_DATA`, maschera viewport.

Apre `MainContent_WindowViewPreview`:

- titolo `Preview`
- 900×500, modale, maximizable, `onEsc` vuoto
- griglia `MainContent_GridPanelViewPreview`, colonne dinamiche dallo schema file
- pulsante `MainContent_CloseViewPreview` testo `Exit`

Preview TX `EQ50-01102.csv`: 33 colonne, 12 righe. Colonne: `POSIZIONE`, `CODICE_CODETEX`, `UNITA_PARTNER`, `PAU_TESTO2`, `UNITA_TARGET`, `CODICE_DDT`, `DATA_DDT`, `CODICE_DDT2`, `DATA_DDT2`, `PCNF_WAID`, `QUANTITA_PRELEVATA_LORDA`, `PCNF_QT`, `UM`, `FATTURA`, `DATA_FATTURA`, `PAU_TESTO3`, `CODICE_PALLET`, `COD_UNITA_PALLET`, `PAU_NOTE`, `FLAG_TAGLIO`, `PEZZA_MAMMA`, `PAU_TESTO4`, `TOT_DIF_01`, `TOT_DIF_02`, `TOT_DIF_03`, `QTA_DIFETTI_GRAVI`, `DIAMETRO`, `PAU_TESTO1`, `Posizione_ORD`, `PEZZA_FORNITORE`, `ORDINE_ACQUISTO`, `POSIZIONE_ORD_ACQ`, `PRELIEVO`. Date nel preview possono contenere `&nbsp;`.

Preview è sola lettura.

### 8.4 Download

Command `Down`, tooltip `Download file`. DirectRequest `isUpload:true` con `ID` e `ID_DATA`. Scarica il file. Non è una scrittura di catalogo, ma è un download. In analisi non è necessario.

---

## 9. Griglia Log transmission

Id: `GridPanelLog`. Si riempie alla selezione di una riga Transmission.

### 9.1 Colonne

Visibili: `Time` (`EVENT_DATE`, `d/m/Y H:i:s`), `Description type event`, `Description event`, `ID`, `ID_REF`, `Source event description`, `Souce event  detail` (typo live: Souce, doppio spazio), `User` (`ID_USER`).

Hidden: `Host error` (`ERROR_TYPE_HOST`), `Source event`, `Code result event`, `Code error`, `Local error` (`ERROR_DESCRIPTION`).

Altri campi store: `DATE_PROCESS`, `EVENT_DATA`, `ERROR_CODE`.

`ID_REF` = ID trasmissione.

### 9.2 Toolbar

- export Excel: `MainContent_btnExportXlsPanelLog` DirectRequest
- `MainContent_btnOpenLogErrorHost` tooltip title `Error host` → DirectRequest `ID=getItemSelected(GridPanelTransmission)` → finestra `Log error host`

### 9.3 Esempio TX OK 1237657, 5 righe, ordine store dal più recente

Il campo visibile `Source event description` contiene il prefisso `Service`.

1. Information / `File EQ50-01102.csv has been sent.` / Service TX Sender / `PO-SendFtp` / source 60
2. Information / `File EQ50-01102.csv attached` / Service TX Core / `Tx-CreateFile` / source 50 / EVENT_DATA `1437496`
3. Information / `12 rows ready for export.` / Service TX Core / `Tx-LoadData`
4. Information / `1 rows ready for export.` / Service TX Core / `Tx-LoadData`
5. Information / `ID trans host 255394 pronta per elaborazione` / Service TX Core / `TX-Core - CollectFromHost (TX): Ponzone`

### 9.4 Esempio RX KO 1237480, 6 righe

1. Error / `File contains errors.` / Service RX Core / `RX-ProcessData` / ERROR_CODE `-130` / `RX CORE - Dati non validi`
2. Warning / `BOI_MATBONIFICOCONCESSO -> Invalid value(ERR; Field Bonifico concesso - 0000000300} is not a numeric value !)` / Service RX Core / `RX-ImportPositional`
3. stesso Warning ripetuto
4. Information / `File downloaded` / Service RX Gateway / `RXGateway-AddFile`
5. Information / `File GIUNTIBT2384_2612210931.TXT deleted from ftp.codetex.com` / Service RX Gateway / `FtpCheckAndGetFiles <FTP>`
6. Information / `File GIUNTIBT2384_2612210931.TXT downloaded from ftp.codetex.com` / Service RX Gateway

### 9.5 Esempio TX Pending, visto in sessione

1 riga Service TX Core, 0 file in Flow data.

### 9.6 Esempio RX ErrGiallo, visto in sessione

Trasmissione 1237423: STATUS `ErrGiallo`, `EVENT_TYPE=190`, RX `PRESENZE IN`. Log DEM senza Error. Log error host con 211 righe, testo `RIGA SCARTATA`.

---

## 10. Finestra Log error host

`MainContent_WindowLogErrorHost`, titolo `Log error host`, 900×500, modale, maximizable, `onEsc` vuoto.

Griglia `MainContent_GridPanelLogErrorHost`, store memory `MainContent_Store4`.

Colonne: `DEM_IDROW` hidden, `DEM_IDTRANS` hidden header `DEM_IDROW`, `DEM_IDFLOW` hidden, `Date` (`DEM_DATEINS`, `d/m/Y`), `Text` (`DEM_TEXTFLD`), `DEM_STATUS` hidden, `Log` (`DEM_LOG`).

Pulsanti: `Extract` (`MainContent_btnLogErrorHostExtract`, export) e `Exit`.

Osservato:

- TX OK 1237657: finestra aperta, 0 righe
- RX KO 1237480: finestra aperta, 0 righe. L’errore era di validazione RX Core, non di host
- RX ErrGiallo: righe host presenti, messaggi di riga scartata

Quindi Log error host non è sinonimo di STATUS KO. Va aperto e letto lo store.

---

## 11. PO view

Toggle `MainContent_btnMonitorView`. DirectRequest maschera viewport. Flag `MainContent_cbxViewMod`.

Entrata osservata:

- `cbxViewMod=true`
- testo pulsante diventa `RX/TX view`
- `TYPE_HIDDEN` torna vuoto, titolo Monitor torna `Monitor`, titolo Transmission torna `Transmission`
- albero: spariscono i nodi `D`. Restano C 2 / P 8 / A 147. Gli actor non hanno figli e non sono espandibili, ma il record resta `leaf:false` e `isLeaf()` è false
- Transmission nasconde `Reworks`, `ID_FLOW`, `DOC TYPE`
- colonne residue: STATUS, PROCESSED DATE, DOC KEY, MASTER_INFO, DELIVERY_TYPE, DATE, ID, EVENT_TYPE, COMPANY, PLANT, ACTOR
- `GridPanelTransmissionData` hidden
- `GridPanelLog` resta visibile
- Send resta disabled anche se prima era enabled
- titolo Transmission torna `Transmission`

Uscita: stesso pulsante, testo torna `PO view`, Flow data e colonne tornano visibili.

In Management Delivery il pulsante PO view è disabled.

---

## 12. Management manual Delivery

Toggle `MainContent_btnManagementDelivery`. Flag `MainContent_cbxManagementDelivery`.

Entrata osservata:

- flag true
- testo pulsante: `Management  Delivery` (due spazi)
- `GridPanelTransmission` hidden
- `GridPanelTransmissionManual` visibile, titolo `Manual delivery transmissions`, 0 righe nel perimetro osservato
- colonne manual: checkbox, STATUS, Preview (`LodingPreview`), PROCESSED DATE, DOC KEY, MASTER_INFO, DELIVERY_TYPE, DATE, ID, ID_FLOW, EVENT_TYPE, COMPANY, PLANT, ACTOR, DOC TYPE
- Log hidden
- Flow data resta visibile
- PO view disabled
- Send disabled
- Monitor tutto zero, titolo Monitor `Monitor`
- albero ancora C 2 / P 8 / A 147 / D 374
- click su C001 in questa modalità: `TYPE_HIDDEN=C`, Monitor resta tutto 0, griglia manuale resta 0
- pulsante Unlock visibile solo in questa modalità

Preview manuale: command `LodingPreview`, DirectRequest `ID` riga, maschera `MainContent_PanelDetail`.

Unlock: `MainContent_btnModPreventivoCampi` tooltip `Unlock Manual Delivery`. Click disabilita subito il pulsante e invia `DATAPACK=Ext.encode(App.GridPanelTransmissionManual.getRowsValues())`. **Scrittura. Non eseguire.**

Export manuale: `exportData('xls')` sullo store Transmission principale, non su quello manuale. Attenzione in replica.

Uscita: secondo click, Transmission e Log tornano visibili, griglia manuale hidden, PO view enabled. Se un nodo era ancora selezionato, i conteggi Monitor del perimetro tornano visibili; il titolo Monitor può restare `Monitor` senza il percorso.

---

## 13. Finestra Send document Code

Abilitata solo con nodo albero `TYPE=D`.

Click `MainContent_btnSend` apre `MainContent_WindowSend`:

- titolo osservato: `Send  (134 id flow) - C001 - CODETEX /AZ - Andezeno /3985 - AGNONA SRL /BEM`
- `134` è l’`ID_FLOW` della foglia BEM selezionata, non un conteggio di flussi. La TX 1233509 della stessa foglia ha `ID_FLOW=134`
- 750×155, modale, `onEsc` vuoto
- testo: `Inserire il codice documento da trasmettere e cliccare su “Start send”`
- campo `MainContent_txtSend` obbligatorio
- `MainContent_btnStarSend` testo `Start send`, timeout 45000, click disabilita il pulsante e lancia DirectRequest

**Start send scrive sul host. Non eseguire.** Chiudere la finestra senza inviare.

---

## 14. Finestra Upload file

`MainContent_WindowUploadFile`, 750×120, `onEsc` vuoto.

- hidden `MainContent_ID_FLOW_SELECT_HIDDEN`
- file field `MainContent_FileUploadFieldUploadFile`, label `File`, `allowBlank:false`, readOnly true, icona folder
- `MainContent_btnStarUploadFile` testo `Upload`, timeout 45000
- before: `Ext.Msg.wait('Saving data and uploading file...', 'Saving')`
- failure: `Error during uploading`

**Upload salva e carica un file RX. Non eseguire.** Aprire e chiudere è sufficiente per l’analisi.

---

## 15. Sequenza standard di lettura

Usare questa sequenza quando l’agente deve ispezionare un flusso senza scrivere.

1. Aprire `FlowsMonitoring.aspx`. Verificare default: Current day OFF, Flow active ON, DayHidden = oggi `ddMMyyyy`, Monitor a zero, Send disabled.
2. Selezionare il nodo albero del perimetro. Attendere titolo Monitor con il percorso e Monitor non più tutto a zero, oppure zero legittimo se non ci sono trasmissioni.
3. Opzionale: Last/Next day/week, Go to day, Reload.
4. Click cella giorno/ora con conteggio > 0, oppure icona `detail`. Attendere titolo `Transmission dd/mm/yyyy HH:00` e store Transmission.
5. Selezionare una riga. Attendere `ID_LOG_HIDDEN` uguale all’ID riga, store Flow data e Log.
6. Se serve il contenuto file: Preview, poi Exit.
7. Se STATUS è ErrGiallo o si sospetta errore host: aprire Log error host, leggere store, Exit.
8. Per trovare un documento: Doc key oppure Master info. Il titolo Transmission cambia. Albero e Monitor restano sul perimetro.
9. Perimetro più stretto: combo Company/Plant/Actor, poi click nodo. Dopo il combo i conteggi Monitor osservati tornano a zero e `TYPE_HIDDEN` è vuoto.
10. Reset All Filter se si deve tornare allo stato albero completo. Se i combo Plant/Actor restano ridotti, ricaricare la pagina.

Attese consigliate: 2–8 secondi, polling ogni 250 ms su titolo, `getCount()`, hidden field. Non usare un solo snapshot immediato.

---

## 16. Relazione con Home

`Home.aspx` non è questa tab. Contiene:

- summary: active flows, actor active flows, transmission OK/KO
- `DEM MONITOR PLANTS - CHECK RX CONNECTION`
- `DEM - HOME -MONITOR LAST 100 FLOWS TRANSMISSION AND EVENTS`

La griglia Home osservata aveva store count 1000, non 100. Campo `STATUS` numerico = EVENT_TYPE (`190`, `390`, `220`, `140`, …). Campo `ID_TRA` = ID trasmissione della tab Monitoring. Un `STATUS` Home `190` non implica Transmission `OK` nella tab Monitoring.

Home serve a trovare un ID. Il dettaglio ora/giorno, file, preview e log stanno in Data Flow Monitoring.

---

## 17. Mappa eventi DirectRequest

| Origine | Action / method | Extra | Maschera |
|---|---|---|---|
| tree itemclick | ItemClick | TEXT, TYPE, id company/plant/actor/doc | PanelMonitoringFlows |
| combo select | Select | CMB COMPANY/PLANT/ACTOR | TreePanelFolders |
| checkbox Current day / Flow active | Change | | nessuna maschera custom nel listener |
| Reset All Filter | click | | ViewportMain |
| Master info / Doc key | click | TYPE MASTER_INFO / DOC_KEY | ViewportMain |
| Send document Code | click | | ViewportMain |
| PO view | click | | ViewportMain |
| Management Delivery | click | | ViewportMain |
| Last/Next day/week, Go to day, Reload | click | | GridPanelMonitoringFlows |
| Monitor cellclick | DirectMethod `cmdDaySelect` | HOUR, V_HOUR, DAY | |
| Monitor command detail | Command | HOUR, V_HOUR, DAY | GridPanelTransmission |
| Transmission row select | Select | ID | PanelDetail |
| Reworks | Command | ID + conferma | GridPanelTransmission |
| Upload button | click | ID_FLOW | ViewportMain |
| Preview file | Command | ID, ID_DATA | ViewportMain |
| Download file | Command | ID, ID_DATA, isUpload | |
| Log error host | click | ID | |
| Unlock Manual Delivery | click | DATAPACK | ViewportMain |
| Start send | click | | WindowSend |
| Upload confirm | click | | WindowUploadFile |

Funzioni client globali: `colorRenderer`, `blackDate`, `exportData`, `exportDataLog`, `cmdDaySelect`, `cmdSetStatus`, `getItemSelected`, `getIsFlowItemSelected`.

`getItemSelected(grid)` → `selection.data.ID` oppure `''`.
`getIsFlowItemSelected(grid)` → `selection.data.ID_FLOW` oppure `''`.

---

## 18. Stati UI riassuntivi

| Stato | TYPE | Send | PO btn | Transmission | Manual grid | Flow data | Log | Monitor |
|---|---|---|---|---|---|---|---|---|
| Load, nessuna selezione | vuoto | disabled | PO view | vuota | hidden | vuota | vuoto | tutti 0 / A, titolo `Monitor` |
| Nodo C/P/A selezionato | C/P/A | disabled | PO view | dopo click cella | hidden | dopo select riga | dopo select riga | conteggi perimetro, titolo con percorso |
| Nodo D selezionato | D | enabled | PO view | dopo click cella | hidden | dopo select riga | dopo select riga | conteggi foglia, titolo con percorso |
| Combo Company/Plant/Actor | vuoto | disabled | PO view | titolo `Transmission`, 0 righe | hidden | vuota | vuoto | osservato tutto 0; titolo Monitor può restare stale |
| PO view | vuoto all’ingresso; actor selezionabile | disabled | RX/TX view | senza Reworks/ID_FLOW/DOC TYPE | hidden | hidden | visibile | all’ingresso titolo `Monitor`; actor senza figli, `leaf:false` |
| Management Delivery | invariato | disabled | disabled | hidden | visibile | visibile | hidden | osservato tutto 0, titolo `Monitor` |

---

## 19. Cosa un agente di replica deve conservare

Se l’obiettivo è replicare la tab, conservare almeno:

1. Albero a 4 livelli con TYPE `C/P/A/D` e id stabili.
2. Filtri default Flow active ON, Current day OFF.
3. Monitor 24×7 con `DAY_n` + `STA_n` e i 5 colori. Titolo Monitor con percorso del nodo selezionato.
4. Click cella → lista Transmission del bucket ora/giorno, titolo con data e ora.
5. Select Transmission → file + log. STATUS e EVENT_TYPE restano campi distinti.
6. Preview a colonne dinamiche.
7. Log error host separato dal log DEM.
8. Filtri Doc key e Master info che cambiano solo la griglia Transmission e il titolo. Applicarne uno svuota il campo dell’altro.
9. Send solo su foglia doc type.
10. Upload solo RX, con titolo plant/actor/doc type.
11. PO view e Management Delivery come modalità, non come pagine separate.
12. Tutte le scritture dietro conferma o pulsante esplicito, mai automatiche al select.

Non replicare come se fossero dati: i conteggi, gli ID trasmissione, i nomi file e i path UNC/relativi osservati. Sono evidenza del 21/12/2026.

---

## 20. Fuori perimetro di questo file

- Credenziali
- Package Oracle e SQL
- Scritture Rework / Unlock / Upload / Start send
- Pagine Configuration
- Log file applicativi locali `FILE_LOG_*.txt`
- Home, salvo il collegamento di lookup descritto al §16
